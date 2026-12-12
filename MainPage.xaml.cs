using System.Buffers.Binary;
using Plugin.Maui.Audio;

namespace DetectorBarulho;

public partial class MainPage : ContentPage
{
    private readonly IAudioStreamer _audioStreamer;
    private bool _isRunning;
    private double? _smoothedLevel;

    public MainPage()
    {
        InitializeComponent();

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

            if (!_audioStreamer.CanStreamAudio)
            {
                SetStatus("Microfone indisponível",
                    "Este dispositivo não permite captura de áudio.", "#FF7D7D");
                return;
            }

            await _audioStreamer.StartAsync();
            _isRunning = true;
            _smoothedLevel = null;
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
                $"Não foi possível acessar o microfone. {ex.Message}", "OK");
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
            ToggleButton.Text = "Iniciar medição";
            ToggleButton.BackgroundColor = Color.FromArgb("#45D6A0");
            ToggleButton.TextColor = Color.FromArgb("#07150F");
            LiveDot.Fill = Color.FromArgb("#66788A");
            LiveLabel.Text = "PARADO";
            LiveLabel.TextColor = Color.FromArgb("#A9B8C8");
            SetStatus("Medição pausada",
                "Inicie novamente quando quiser medir o ambiente.", "#91A4BA");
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
    }

    private void UpdateLevel(double level)
    {
        if (!_isRunning)
        {
            return;
        }

        LevelLabel.Text = $"{level:0.0}";
        LevelMeter.Progress = Math.Clamp((level + 60) / 60, 0, 1);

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
}
