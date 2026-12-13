namespace DetectorBarulho.Services;

internal sealed class NoiseTimelineDrawable : IDrawable
{
    private const double WindowSeconds = 60;
    private const double MinimumLevel = -60;
    private const double MaximumLevel = 0;
    private readonly List<(double ElapsedSeconds, double Level)> _samples = new();

    public void Clear() => _samples.Clear();

    public void AddSample(double elapsedSeconds, double level)
    {
        _samples.Add((elapsedSeconds, Math.Clamp(level, MinimumLevel, MaximumLevel)));
        _samples.RemoveAll(sample => elapsedSeconds - sample.ElapsedSeconds > WindowSeconds);
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        const float leftPadding = 38;
        const float topPadding = 8;
        const float rightPadding = 6;
        const float bottomPadding = 28;

        if (dirtyRect.Width <= leftPadding + rightPadding
            || dirtyRect.Height <= topPadding + bottomPadding)
        {
            return;
        }

        var plot = new RectF(
            dirtyRect.Left + leftPadding,
            dirtyRect.Top + topPadding,
            dirtyRect.Width - leftPadding - rightPadding,
            dirtyRect.Height - topPadding - bottomPadding);

        canvas.FontColor = Color.FromArgb("#91A4BA");
        canvas.FontSize = 10;
        canvas.StrokeColor = Color.FromArgb("#26374A");
        canvas.StrokeSize = 1;

        foreach (var level in new[] { -60, -40, -20, 0 })
        {
            var y = plot.Bottom - (float)((level - MinimumLevel)
                / (MaximumLevel - MinimumLevel) * plot.Height);
            canvas.DrawLine(plot.Left, y, plot.Right, y);
            canvas.DrawString($"{level}", dirtyRect.Left, y - 8, leftPadding - 5, 16,
                HorizontalAlignment.Right, VerticalAlignment.Center);
        }

        canvas.DrawString("60 s", plot.Left, plot.Bottom + 5, 35, 18,
            HorizontalAlignment.Left, VerticalAlignment.Center);
        canvas.DrawString("agora", plot.Right - 38, plot.Bottom + 5, 38, 18,
            HorizontalAlignment.Right, VerticalAlignment.Center);

        if (_samples.Count == 0)
        {
            return;
        }

        var latestElapsedSeconds = _samples[^1].ElapsedSeconds;
        var path = new PathF();
        for (var index = 0; index < _samples.Count; index++)
        {
            var sample = _samples[index];
            var secondsAgo = latestElapsedSeconds - sample.ElapsedSeconds;
            var x = plot.Right - (float)(secondsAgo / WindowSeconds * plot.Width);
            var y = plot.Bottom - (float)((sample.Level - MinimumLevel)
                / (MaximumLevel - MinimumLevel) * plot.Height);

            if (index == 0)
            {
                path.MoveTo(x, y);
            }
            else
            {
                path.LineTo(x, y);
            }
        }

        canvas.StrokeColor = Color.FromArgb("#45D6A0");
        canvas.StrokeSize = 2;
        canvas.DrawPath(path);

        var lastSample = _samples[^1];
        var lastY = plot.Bottom - (float)((lastSample.Level - MinimumLevel)
            / (MaximumLevel - MinimumLevel) * plot.Height);
        canvas.FillColor = Color.FromArgb("#45D6A0");
        canvas.FillCircle(plot.Right, lastY, 3.5f);
    }
}
