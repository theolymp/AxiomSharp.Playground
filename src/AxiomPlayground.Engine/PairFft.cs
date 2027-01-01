using System.Numerics;
using AxiomSharp.SignalProcessing;

namespace AxiomPlayground.Engine;

/// <summary>
/// Power spectra of real segments for the pictures: one plan of twiddle factors for every segment of a length, and two
/// real segments per complex transform. It works on plain numbers, which the interpreted runtime of the browser runs
/// about ten times as fast as a transform on complex values.
/// </summary>
/// <remarks>
/// With $z = a + ib$ the transforms of the two segments are $A_k = (Z_k + \overline{Z_{N-k}})/2$ and
/// $B_k = (Z_k - \overline{Z_{N-k}})/(2i)$, so $\lvert A_k\rvert^2$ and $\lvert B_k\rvert^2$ need one transform of length $N$.
/// </remarks>
internal sealed class PairFft
{
    private readonly int _n;
    private readonly double[] _cos, _sin, _re, _im;
    private readonly int[] _reversed;

    public PairFft(int length)
    {
        if (length < 2 || !BitOperations.IsPow2(length)) throw new ArgumentException("The length must be a power of two.", nameof(length));
        _n = length;
        (_cos, _sin, _re, _im) = (new double[length / 2], new double[length / 2], new double[length], new double[length]);
        for (int t = 0; t < length / 2; t++) (_sin[t], _cos[t]) = Math.SinCos(-2 * Math.PI * t / length);
        _reversed = new int[length];
        for (int i = 1; i < length; i++) _reversed[i] = (_reversed[i >> 1] >> 1) | ((i & 1) != 0 ? length >> 1 : 0);
    }

    /// <summary>
    /// The squared magnitudes of the bins $0$ to $N/2$ of one or two real segments of length $N$; an empty
    /// <paramref name="b"/> counts as silence.
    /// </summary>
    public void Power(ReadOnlySpan<double> a, ReadOnlySpan<double> b, Span<double> powerA, Span<double> powerB)
    {
        for (int i = 0; i < _n; i++)
        {
            int to = _reversed[i];
            _re[to] = a[i];
            _im[to] = b.IsEmpty ? 0 : b[i];
        }
        Transform();
        for (int k = 0; k <= _n / 2; k++)
        {
            int m = (_n - k) & (_n - 1);
            double sumRe = _re[k] + _re[m], differenceRe = _re[k] - _re[m], sumIm = _im[k] + _im[m], differenceIm = _im[k] - _im[m];
            powerA[k] = (sumRe * sumRe + differenceIm * differenceIm) / 4;
            if (!powerB.IsEmpty) powerB[k] = (sumIm * sumIm + differenceRe * differenceRe) / 4;
        }
    }

    private void Transform()
    {
        double[] re = _re, im = _im, cos = _cos, sin = _sin;
        for (int half = 1; half < _n; half <<= 1)
        {
            int step = _n / (2 * half);
            for (int k = 0; k < half; k++)
            {
                double c = cos[k * step], s = sin[k * step];
                for (int i = k; i < _n; i += 2 * half)
                {
                    int j = i + half;
                    double xr = re[j] * c - im[j] * s, xi = re[j] * s + im[j] * c;
                    re[j] = re[i] - xr;
                    im[j] = im[i] - xi;
                    re[i] += xr;
                    im[i] += xi;
                }
            }
        }
    }

    /// <summary>
    /// Welch's averaged periodogram with Hann windows and half overlap: the values of
    /// <see cref="SpectralEstimation.Welch(ReadOnlySpan{double}, int, double, double, WindowType)"/>.
    /// </summary>
    public static PowerSpectrum Welch(ReadOnlySpan<double> x, int segmentLength, double sampleRate)
    {
        var plan = new PairFft(segmentLength);
        var window = WindowFunctions.Create(WindowType.Hann, segmentLength);
        int bins = segmentLength / 2 + 1, hop = segmentLength / 2, count = (x.Length - segmentLength) / hop + 1;
        double energy = 0;
        foreach (double w in window) energy += w * w;
        double[] a = new double[segmentLength], b = new double[segmentLength], first = new double[bins], second = new double[bins], sum = new double[bins];
        for (int segment = 0; segment < count; segment += 2)
        {
            NotebookHelpers.CheckBudget();
            bool pair = segment + 1 < count;
            for (int i = 0; i < segmentLength; i++) a[i] = x[segment * hop + i] * window[i];
            if (pair)
                for (int i = 0; i < segmentLength; i++) b[i] = x[(segment + 1) * hop + i] * window[i];
            plan.Power(a, pair ? b : [], first, pair ? second : []);
            for (int k = 0; k < bins; k++) sum[k] += pair ? first[k] + second[k] : first[k];
        }
        for (int k = 0; k < bins; k++)
        {
            sum[k] /= count * sampleRate * energy;
            if (k > 0 && k < segmentLength / 2) sum[k] *= 2;
        }
        return new PowerSpectrum([.. Enumerable.Range(0, bins).Select(k => k * sampleRate / segmentLength)], [.. sum]);
    }
}
