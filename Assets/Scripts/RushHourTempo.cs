using System;

// Waveform-similarity overlap-add. Advance the source clock at the requested
// tempo, but play the samples inside each short section at the recorded rate.
internal sealed class RushHourTempo
{
    readonly float[] source, block, blend;
    readonly int channels, hop, radius, lastStart;
    int previous = -1, available;
    double cursor;
    volatile float speed = 1f;

    public float Speed { get => speed; set => speed = value; }

    public RushHourTempo(float[] interleavedSource, int channels, int sampleRate)
    {
        source = interleavedSource;
        this.channels = channels;
        hop = sampleRate / 25;
        radius = sampleRate / 100;
        block = new float[hop * channels];
        blend = new float[sampleRate / 75];
        lastStart = source.Length / channels - hop - blend.Length;
        for (int i = 0; i < blend.Length; i++)
            blend[i] = .5f - .5f * (float)Math.Cos(Math.PI * i / (blend.Length - 1));
    }

    public void Seek(int position)
    {
        cursor = position % (lastStart + 1);
        previous = -1;
        available = 0;
    }

    // Unity can request any buffer size. Keep the unused tail between callbacks.
    public void Read(float[] output)
    {
        for (int offset = 0; offset < output.Length;)
        {
            if (available == 0) NextBlock();
            int count = Math.Min(available, output.Length - offset);
            Array.Copy(block, block.Length - available, output, offset, count);
            available -= count;
            offset += count;
        }
    }

    void NextBlock()
    {
        if (cursor > lastStart) cursor = 0;
        int target = (int)cursor;
        int start = previous < 0 ? target : Align(previous + hop, target);
        Array.Copy(source, start * channels, block, 0, block.Length);
        if (previous >= 0)
        {
            int tail = (previous + hop) * channels;
            for (int i = 0, k = 0; i < blend.Length; i++)
            for (int c = 0; c < channels; c++, k++)
                block[k] = source[tail + k] + blend[i] * (block[k] - source[tail + k]);
        }
        previous = start;
        cursor += hop * (double)speed;
        available = block.Length;
    }

    // One shared alignment preserves the stereo image. Search coarsely first,
    // then refine to a single sample without allocating on the audio thread.
    int Align(int tail, int target)
    {
        if (target == tail) return target;
        int best = target;
        double bestScore = double.NegativeInfinity;
        for (int step = 4; step >= 1; step /= 4)
        {
            int range = step == 4 ? radius : 4;
            int from = Math.Max(0, best - range), to = Math.Min(lastStart, best + range);
            for (int pos = from; pos <= to; pos += step)
            {
                double dot = 0, energy = 1e-10;
                for (int c = 0; c < channels; c++)
                for (int j = c; j < blend.Length * channels; j += channels * 4)
                {
                    float a = source[tail * channels + j];
                    float b = source[pos * channels + j];
                    dot += a * b;
                    energy += a * a + b * b;
                }
                double distance = (double)(pos - target) / radius;
                double score = 2 * dot / energy - .06 * distance * distance;
                if (score > bestScore) { bestScore = score; best = pos; }
            }
        }
        return best;
    }
}
