using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace DetectorBarulho.Services;

internal sealed class YamnetMotorcycleClassifier : IDisposable
{
    public const int CaptureSampleRate = 44100;
    public const int CaptureWindowSamples = 42336;

    private const int ModelSampleRate = 16000;
    private const int ModelWindowSamples = 15360;
    private const int MotorcycleClassIndex = 320;

    private readonly InferenceSession _session;

    private YamnetMotorcycleClassifier(byte[] model)
    {
        _session = new InferenceSession(model);
    }

    public static async Task<YamnetMotorcycleClassifier> CreateAsync()
    {
        await using var modelStream =
            await FileSystem.OpenAppPackageFileAsync("yamnet.onnx");
        using var buffer = new MemoryStream();
        await modelStream.CopyToAsync(buffer);
        return new YamnetMotorcycleClassifier(buffer.ToArray());
    }

    public float PredictMotorcycleScore(short[] pcmSamples)
    {
        if (pcmSamples.Length != CaptureWindowSamples)
        {
            throw new ArgumentException(
                $"Expected {CaptureWindowSamples} audio samples.", nameof(pcmSamples));
        }

        var waveform = Resample(pcmSamples);
        var inputTensor = new DenseTensor<float>(waveform, new[] { waveform.Length });
        var inputs = new[]
        {
            NamedOnnxValue.CreateFromTensor("waveform", inputTensor)
        };

        using var results = _session.Run(inputs);
        var scores = results
            .Single(result => result.Name == "output_0")
            .AsTensor<float>();

        if (scores.Rank != 2 || scores.Dimensions[1] <= MotorcycleClassIndex)
        {
            throw new InvalidDataException("YAMNet returned an unexpected score shape.");
        }

        var motorcycleScore = 0f;
        for (var frame = 0; frame < scores.Dimensions[0]; frame++)
        {
            motorcycleScore = Math.Max(motorcycleScore, scores[frame, MotorcycleClassIndex]);
        }

        return motorcycleScore;
    }

    public void Dispose()
    {
        _session.Dispose();
    }

    private static float[] Resample(short[] pcmSamples)
    {
        var waveform = new float[ModelWindowSamples];
        var sampleRateRatio = (double)CaptureSampleRate / ModelSampleRate;

        for (var index = 0; index < waveform.Length; index++)
        {
            var sourcePosition = index * sampleRateRatio;
            var firstIndex = (int)sourcePosition;
            var secondIndex = Math.Min(firstIndex + 1, pcmSamples.Length - 1);
            var fraction = (float)(sourcePosition - firstIndex);
            var firstSample = pcmSamples[firstIndex] / 32768f;
            var secondSample = pcmSamples[secondIndex] / 32768f;
            waveform[index] = firstSample + ((secondSample - firstSample) * fraction);
        }

        return waveform;
    }
}
