namespace AudioCompressor.UI;

/// <summary>
/// A custom control that renders a PCM waveform. Kept separate from the main
/// form so drawing logic has a single responsibility and can be reused.
/// </summary>
public sealed class WaveformControl : Control
{
    private short[] _samples = Array.Empty<short>();

    public WaveformControl()
    {
        // Reduce flicker: draw to an off-screen buffer, then blit once.
        SetStyle(ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.AllPaintingInWmPaint
               | ControlStyles.UserPaint, true);
        BackColor = Color.FromArgb(24, 26, 32);
    }

    public void SetSamples(short[] samples)
    {
        _samples = samples ?? Array.Empty<short>();
        Invalidate(); // request a repaint
    }

    public void Clear()
    {
        _samples = Array.Empty<short>();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        int midY = Height / 2;

        // Center line.
        using var axisPen = new Pen(Color.FromArgb(60, 64, 72));
        g.DrawLine(axisPen, 0, midY, Width, midY);

        if (_samples.Length == 0 || Width <= 0)
            return;

        // One vertical line per horizontal pixel, spanning min..max of the
        // samples that fall in that pixel column. This downsamples the
        // (possibly millions of) samples to screen width for fast drawing.
        using var wavePen = new Pen(Color.FromArgb(0, 200, 160));
        int samplesPerPixel = Math.Max(1, _samples.Length / Width);

        for (int x = 0; x < Width; x++)
        {
            int start = x * samplesPerPixel;
            int end = Math.Min(start + samplesPerPixel, _samples.Length);
            if (start >= _samples.Length) break;

            short min = short.MaxValue, max = short.MinValue;
            for (int i = start; i < end; i++)
            {
                if (_samples[i] < min) min = _samples[i];
                if (_samples[i] > max) max = _samples[i];
            }

            int yMin = midY - (int)(min / 32768.0 * midY);
            int yMax = midY - (int)(max / 32768.0 * midY);
            g.DrawLine(wavePen, x, yMin, x, yMax);
        }
    }
}
