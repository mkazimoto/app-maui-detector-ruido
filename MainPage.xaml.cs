using System.Buffers.Binary;
using DetectorBarulho.Services;
using Plugin.Maui.Audio;

namespace DetectorBarulho;

public partial class MainPage : ContentPage
{
    private readonly IAudioStreamer _audioStreamer;
    private readonly AlertHistoryService _alertHistoryService = new();
    private readonly object _analysisBufferLock = new();
    private readonly List<short> _analysisBuffer = new(YamnetMotorcycleClassifier.CaptureWindowSamples);
    private readonly SemaphoreSlim _inferenceGate = new(1, 1);
    private readonly NoiseTimelineDrawable _noiseTimelineDrawable = new();
    private readonly System.Diagnostics.Stopwatch _timelineStopwatch = new();
    private YamnetMotorcycleClassifier? _motorcycleClassifier;
    private double _motorcycleDetectionThreshold = 0.2;
    private double _lastTimelineSampleSeconds = double.NegativeInfinity;
    private bool _motorcycleAlertActive;
    private bool _isRunning;
    private double? _smoothedLevel;
    private int _inferenceFaulted;

    public MainPage()
    {
        InitializeComponent();

        NoiseTimelineChart.Drawable = _noiseTimelineDrawable;
        _audioStreamer = AudioManager.Current.CreateStreamer();
        _audioStreamer.Options.SampleRate = 44100;
        _audioStreamer.Options.Channels = ChannelType.Mono;
        _audioStreamer.Options.BitDepth = BitDepth.Pcm16bit;
        _audioStreamer.OnAudioCaptured += OnAudioCaptured;
    }

    private async void OnToggleClicked(object? sender, EventArgs e)
    {
        ToggleButton.IsEnabled = false;

        try
        {
            if (_isRunning)
            {
                await StopMonitoringAsync(showErrors: true);
                return;
            }

            var permission = await Permissions.RequestAsync<Permissions.Microphone>();
            if (permission != PermissionStatus.Granted)
            {
                SetStatus("Acesso ao microfone necessário",
                    "Permita o uso do microfone nas configurações do dispositivo.",
                    "#FFB454");
                await DisplayAlertAsync("Permissão necessária",
                    "O detector precisa do microfone para medir o nível de ruído. Nenhum áudio é salvo.",
                    "Entendi");
                return;
            }

            try
            {
                _motorcycleClassifier ??= await YamnetMotorcycleClassifier.CreateAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Falha ao carregar o YAMNet: {ex}");
                SetMotorcycleDetectionStatus("Falha ao carregar o modelo",
                    "Não foi possível inicializar a detecção por IA.", "#FF7D7D");
                await DisplayAlertAsync("Erro no modelo de áudio",
                    $"Não foi possível carregar o YAMNet. {ex.Message}", "OK");
                return;
            }

            if (!_audioStreamer.CanStreamAudio)
            {
                SetStatus("Microfone indisponível",
                    "Este dispositivo não permite captura de áudio.", "#FF7D7D");
                return;
            }

            lock (_analysisBufferLock)
            {
                _analysisBuffer.Clear();
            }
            _motorcycleAlertActive = false;
            Interlocked.Exchange(ref _inferenceFaulted, 0);
            _noiseTimelineDrawable.Clear();
            NoiseTimelineChart.Invalidate();
            NoiseTimelineEmpty.IsVisible = true;
            _lastTimelineSampleSeconds = double.NegativeInfinity;
            await _audioStreamer.StartAsync();
            _isRunning = true;
            _timelineStopwatch.Restart();
            _smoothedLevel = null;
            SetMotorcycleDetectionStatus("Analisando áudio...",
                "YAMNet processa o som localmente; o áudio não é salvo.", "#45D6A0");
            ToggleButton.Text = "Parar medição";
            ToggleButton.BackgroundColor = Color.FromArgb("#26374A");
            ToggleButton.TextColor = Color.FromArgb("#F4F7FB");
            LiveDot.Fill = Color.FromArgb("#45D6A0");
            LiveLabel.Text = "AO VIVO";
            LiveLabel.TextColor = Color.FromArgb("#45D6A0");
            SetStatus("Ouvindo o ambiente",
                "A leitura é atualizada continuamente.", "#45D6A0");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Falha ao iniciar a medição: {ex}");
            SetStatus("Não foi possível iniciar",
                "Confira a permissão do microfone e tente novamente.", "#FF7D7D");
            await DisplayAlertAsync("Erro na medição",
                $"Não foi possível iniciar a medição. {ex.Message}", "OK");
        }
        finally
        {
            ToggleButton.IsEnabled = true;
        }
    }

    private async Task StopMonitoringAsync(bool showErrors)
    {
        if (!_isRunning)
        {
            return;
        }

        try
        {
            await _audioStreamer.StopAsync();
            _isRunning = false;
            _timelineStopwatch.Stop();
            lock (_analysisBufferLock)
            {
                _analysisBuffer.Clear();
            }
            ToggleButton.Text = "Iniciar medição";
            ToggleButton.BackgroundColor = Color.FromArgb("#45D6A0");
            ToggleButton.TextColor = Color.FromArgb("#07150F");
            LiveDot.Fill = Color.FromArgb("#66788A");
            LiveLabel.Text = "PARADO";
            LiveLabel.TextColor = Color.FromArgb("#A9B8C8");
            SetStatus("Medição pausada",
                "Inicie novamente quando quiser medir o ambiente.", "#91A4BA");
            SetMotorcycleDetectionStatus("Parado",
                "Inicie a medição para analisar o áudio.", "#91A4BA");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Falha ao parar a medição: {ex}");
            if (showErrors)
            {
                await DisplayAlertAsync("Erro na medição",
                    $"Não foi possível encerrar a captura de áudio. {ex.Message}", "OK");
            }
        }
    }

    private void OnAudioCaptured(object? sender, AudioStreamEventArgs e)
    {
        var samples = e.Audio.Length / sizeof(short);
        if (samples == 0)
        {
            return;
        }

        double sumOfSquares = 0;
        for (var index = 0; index < samples; index++)
        {
            var sample = BinaryPrimitives.ReadInt16LittleEndian(e.Audio.AsSpan(index * 2, 2));
            var normalizedSample = sample / 32768d;
            sumOfSquares += normalizedSample * normalizedSample;
        }

        var rms = Math.Sqrt(sumOfSquares / samples);
        var level = rms > 0 ? 20 * Math.Log10(rms) : -96;
        _smoothedLevel = _smoothedLevel is null
            ? level
            : _smoothedLevel.Value + (level - _smoothedLevel.Value) * 0.35;

        var smoothedLevel = _smoothedLevel.Value;
        MainThread.BeginInvokeOnMainThread(() => UpdateLevel(smoothedLevel));

        List<short[]> completedWindows = new();
        lock (_analysisBufferLock)
        {
            for (var index = 0; index < samples; index++)
            {
                var sample = BinaryPrimitives.ReadInt16LittleEndian(e.Audio.AsSpan(index * 2, 2));
                _analysisBuffer.Add(sample);

                if (_analysisBuffer.Count == YamnetMotorcycleClassifier.CaptureWindowSamples)
                {
                    completedWindows.Add(_analysisBuffer.ToArray());
                    _analysisBuffer.Clear();
                }
            }
        }

        foreach (var window in completedWindows)
        {
            _ = AnalyzeMotorcycleAsync(window);
        }
    }

    private async Task AnalyzeMotorcycleAsync(short[] samples)
    {
        if (!_isRunning || Volatile.Read(ref _inferenceFaulted) != 0)
        {
            return;
        }

        await _inferenceGate.WaitAsync();
        try
        {
            var classifier = _motorcycleClassifier;
            if (classifier is null || !_isRunning)
            {
                return;
            }

            var score = await Task.Run(() => classifier.PredictMotorcycleScore(samples));
            MainThread.BeginInvokeOnMainThread(async () =>
                await UpdateMotorcycleDetectionAsync(score));
        }
        catch (Exception ex)
        {
            if (Interlocked.Exchange(ref _inferenceFaulted, 1) == 0)
            {
                System.Diagnostics.Debug.WriteLine($"Falha ao classificar áudio com YAMNet: {ex}");
                MainThread.BeginInvokeOnMainThread(() =>
                    SetMotorcycleDetectionStatus("Falha na análise do áudio",
                        "A detecção por IA foi interrompida. Consulte o log de depuração.",
                        "#FF7D7D"));
            }
        }
        finally
        {
            _inferenceGate.Release();
        }
    }

    private async Task UpdateMotorcycleDetectionAsync(float score)
    {
        if (!_isRunning)
        {
            return;
        }

        var detected = score >= _motorcycleDetectionThreshold;
        if (detected && !_motorcycleAlertActive)
        {
            _motorcycleAlertActive = true;
            var alert = new NoiseAlert
            {
                OccurredAt = DateTime.UtcNow,
                NoiseIntensityDbfs = _smoothedLevel ?? -96,
                NoiseType = "Moto"
            };

            try
            {
                await _alertHistoryService.AddAsync(alert);
                await RefreshAlertHistoryAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Falha ao registrar alerta no SQLite: {ex}");
                await DisplayAlertAsync("Erro no histórico de alertas",
                    $"Não foi possível salvar o alerta. {ex.Message}", "OK");
            }
        }
        else if (!detected)
        {
            _motorcycleAlertActive = false;
        }

        SetMotorcycleDetectionStatus(
            detected ? $"Moto detectada ({score:P0})" : $"Moto não identificada ({score:P0})",
            "Classificação de áudio experimental; confirme o resultado no ambiente real.",
            detected ? "#FFB454" : "#45D6A0");
    }

    private async Task RefreshAlertHistoryAsync()
    {
        var alerts = await _alertHistoryService.GetRecentAsync(20);
        AlertHistoryList.Children.Clear();
        AlertHistoryEmpty.IsVisible = alerts.Count == 0;

        foreach (var alert in alerts)
        {
            var occurredAt = alert.OccurredAt.ToLocalTime();
            AlertHistoryList.Children.Add(new Border
            {
                Padding = new Thickness(12, 10),
                BackgroundColor = Color.FromArgb("#172638"),
                StrokeThickness = 0,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle
                {
                    CornerRadius = new CornerRadius(14)
                },
                Content = new VerticalStackLayout
                {
                    Spacing = 3,
                    Children =
                    {
                        new Label
                        {
                            Text = $"Moto detectada · {occurredAt:dd/MM/yyyy} às {occurredAt:HH:mm:ss}",
                            FontSize = 13,
                            FontAttributes = FontAttributes.Bold,
                            TextColor = Color.FromArgb("#F4F7FB")
                        },
                        new Label
                        {
                            Text = $"Intensidade do ruído: {alert.NoiseIntensityDbfs:0.0} dBFS",
                            FontSize = 12,
                            TextColor = Color.FromArgb("#A9B8C8")
                        }
                    }
                }
            });
        }
    }

    private void SetMotorcycleDetectionStatus(string title, string hint, string color)
    {
        MotorcycleDetectionLabel.Text = title;
        MotorcycleDetectionHint.Text = hint;
        MotorcycleDetectionLabel.TextColor = Color.FromArgb(color);
    }

    private void UpdateLevel(double level)
    {
        if (!_isRunning)
        {
            return;
        }

        LevelLabel.Text = $"{level:0.0}";
        LevelMeter.Progress = Math.Clamp((level + 60) / 60, 0, 1);

        var elapsedSeconds = _timelineStopwatch.Elapsed.TotalSeconds;
        if (elapsedSeconds - _lastTimelineSampleSeconds >= 1)
        {
            _noiseTimelineDrawable.AddSample(elapsedSeconds, level);
            _lastTimelineSampleSeconds = elapsedSeconds;
            NoiseTimelineEmpty.IsVisible = false;
            NoiseTimelineChart.Invalidate();
        }

        if (level >= ThresholdSlider.Value)
        {
            LevelMeter.ProgressColor = Color.FromArgb("#FFB454");
            SetStatus("Ruído elevado",
                "O nível atingiu o limite configurado.", "#FFB454");
        }
        else if (level >= -35)
        {
            LevelMeter.ProgressColor = Color.FromArgb("#45D6A0");
            SetStatus("Ambiente moderado",
                "O nível está abaixo do alerta configurado.", "#45D6A0");
        }
        else
        {
            LevelMeter.ProgressColor = Color.FromArgb("#45D6A0");
            SetStatus("Ambiente silencioso",
                "O nível está abaixo do alerta configurado.", "#45D6A0");
        }
    }

    private void OnThresholdChanged(object? sender, ValueChangedEventArgs e)
    {
        ThresholdLabel.Text = $"{e.NewValue:0} dBFS";
    }

    private void OnMotorcycleThresholdChanged(object? sender, ValueChangedEventArgs e)
    {
        _motorcycleDetectionThreshold = e.NewValue / 100;
        MotorcycleThresholdLabel.Text = $"{e.NewValue:0}%";
    }

    private void SetStatus(string title, string hint, string color)
    {
        StatusLabel.Text = title;
        StatusHint.Text = hint;
        StatusLabel.TextColor = Color.FromArgb(color);
    }

    protected override async void OnDisappearing()
    {
        await StopMonitoringAsync(showErrors: false);
        base.OnDisappearing();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        try
        {
            await RefreshAlertHistoryAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Falha ao carregar o histórico de alertas: {ex}");
            await DisplayAlertAsync("Erro no histórico de alertas",
                $"Não foi possível carregar os alertas salvos. {ex.Message}", "OK");
        }
    }
}
