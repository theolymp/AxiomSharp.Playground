namespace AxiomPlayground.Engine;

/// <summary>
/// The integrated loudness of ITU-R BS.1770 alone, in plain loops. <c>LoudnessMeter.Measure</c> gives the same number,
/// but it also computes true peak and short-term values, which in the browser costs many seconds for ten seconds of
/// sound.
/// </summary>
/// <remarks>
/// Each channel passes the K-weighting, a high shelf and a high-pass. With $z_j$ the weighted mean square of block $j$
/// (400 ms, one every 100 ms), the loudness is $-0.691 + 10 \log_{10} \bar z$, averaged over the blocks above
/// $-70$ LUFS and no more than 10 LU below the mean of those.
/// </remarks>
internal static class QuickLoudness
{
    /// <summary>Loudness in LUFS of one, two or six (5.1) channels of equal length; $-\infty$ for silence.</summary>
    public static double Integrated(IReadOnlyList<double[]> channels, double rate)
    {
        double[] weights = channels.Count == 6 ? [1, 1, 1, 0, 1.41, 1.41] : [1, 1];
        var energy = new double[channels[0].Length];
        for (int c = 0; c < channels.Count; c++)
            if (weights[c] != 0) Weigh(channels[c], rate, weights[c], energy);

        int size = (int)Math.Round(0.4 * rate), hop = (int)Math.Round(0.1 * rate);
        var blocks = new List<double>();
        for (int start = 0; start + size <= energy.Length; start += hop)
        {
            double sum = 0;
            for (int n = start; n < start + size; n++) sum += energy[n];
            if (Lufs(sum / size) > -70) blocks.Add(sum / size);
        }
        if (blocks.Count == 0) return double.NegativeInfinity;
        double threshold = blocks.Average() * 0.1;
        return Lufs(blocks.Where(p => p > threshold).Average());
    }

    private static double Lufs(double power) => -0.691 + 10 * Math.Log10(power);

    // adds weight * y[n]^2 of the K-weighted channel to the energy
    private static void Weigh(double[] x, double rate, double weight, double[] energy)
    {
        double b0 = 1.53512485958697, b1 = -2.69169618940638, b2 = 1.19839281085285, a1 = -1.69065929318241, a2 = 0.73248077421585;
        double c1 = -1.99004745483398, c2 = 0.99007225036621;
        if (rate != 48000) // the standard gives the numbers for 48 kHz; other rates follow from the analog prototype
        {
            double k = Math.Tan(Math.PI * 1681.974450955533 / rate), q = 0.7071752369554196;
            double vh = Math.Pow(10, 3.999843853973347 / 20), vb = Math.Pow(vh, 0.4996667741545416);
            double a0 = 1 + k / q + k * k;
            (b0, b1, b2) = ((vh + vb * k / q + k * k) / a0, 2 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0);
            (a1, a2) = (2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0);
            k = Math.Tan(Math.PI * 38.13547087602444 / rate);
            q = 0.5003270373238773;
            a0 = 1 + k / q + k * k;
            (c1, c2) = (2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0);
        }
        double s1 = 0, s2 = 0, t1 = 0, t2 = 0; // transposed direct form II, shelf then high-pass 1, -2, 1
        for (int n = 0; n < x.Length; n++)
        {
            double v = x[n];
            double y = b0 * v + s1;
            s1 = b1 * v - a1 * y + s2;
            s2 = b2 * v - a2 * y;
            double z = y + t1;
            t1 = -2 * y - c1 * z + t2;
            t2 = y - c2 * z;
            energy[n] += weight * z * z;
        }
    }
}
