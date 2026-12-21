# Draws the installer background: a beam enters from the left, the Setup window hides the prism, and the light leaves
# in OpTicX colours. Setup shows it full screen behind its own window, so the interesting parts sit at the sides.
param(
    [Parameter(Mandatory)][string[]]$Replace,   # .bmp or .jpg files to write; files inside a mounted image are taken over first
    [Parameter(Mandatory)][string]$Logo,   # assets/brand/png/logo-dark.png
    [int]$Width = 1920, [int]$Height = 1080
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
if (-not ('OpTicXSetupArt' -as [type])) {
    Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class OpTicXSetupArt
{
    static readonly double[][] Spectrum = { new[]{8.0,201,245}, new[]{22.0,139,255}, new[]{31.0,95,224}, new[]{118.0,85,247}, new[]{196.0,70,232} };
    static readonly double[][] Facets = { new[]{50.0,25,8,201,245}, new[]{75.0,50,22,139,255}, new[]{50.0,75,118,85,247}, new[]{25.0,50,31,95,224} };
    static double Smooth(double a, double b, double v) { v = Math.Max(0, Math.Min(1, (v - a) / (b - a))); return v * v * (3 - 2 * v); }

    public static Bitmap Draw(int w, int h)
    {
        var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
        var row = new byte[data.Stride];
        var rnd = new Random(11);
        var stars = new double[90][];
        for (int i = 0; i < stars.Length; i++) stars[i] = new[] { rnd.NextDouble() * 1920, rnd.NextDouble() * 1080, 0.7 + rnd.NextDouble() * 1.3, 0.15 + rnd.NextDouble() * 0.5 };
        for (int py = 0; py < h; py++)
        {
            double y = py * 1080.0 / h;
            for (int pxi = 0; pxi < w; pxi++)
            {
                double x = pxi * 1920.0 / w, dx = x - 960, dy = y - 540;
                double pool = Math.Exp(-(dx * dx / 520000 + dy * dy / 200000));
                double r = 5 + 9 * pool, g = 9 + 20 * pool, b = 20 + 52 * pool;

                // Glass facets: the isotype, very large, behind the window.
                double ix = dx / 14.5 + 50, iy = dy / 14.5 + 50;
                foreach (var f in Facets)
                {
                    double e = (21.5 - Math.Abs(ix - f[0]) - Math.Abs(iy - f[1])) * 14.5 / 1.4142;
                    double fill = e > 0 ? (iy < f[1] ? 0.17 : 0.10) * Math.Min(1, e + 0.5) : 0;
                    double glow = 0.55 * Math.Exp(-Math.Abs(e) / 1.1) + 0.16 * Math.Exp(-Math.Abs(e) / 22);
                    double a = fill + glow;
                    r += f[2] * a; g += f[3] * a; b += f[4] * a;
                }

                // Incoming white beam.
                double bd = Math.Abs(y - (540 + (960 - x) * 0.14));
                double beam = (1 - Smooth(900, 1000, x)) * (0.55 + 0.45 * Smooth(0, 800, x)) * (0.95 * Math.Exp(-bd * bd / 18) + 0.30 * Math.Exp(-bd / 16) + 0.09 * Math.Exp(-bd / 85));
                r += 205 * beam; g += 236 * beam; b += 255 * beam;

                // Dispersed light: colour depends on the angle, with fine rays inside.
                if (dx > 0)
                {
                    double t = (Math.Atan2(dy, dx) * 180 / Math.PI + 25) / 50, d = Math.Sqrt(dx * dx + dy * dy);
                    double edge = Smooth(-0.10, 0.10, t) * (1 - Smooth(0.90, 1.10, t)) * Smooth(0, 160, d);
                    if (edge > 0)
                    {
                        double c = Math.Max(0, Math.Min(0.9999, t)) * (Spectrum.Length - 1); int k = (int)c; double m = c - k; m = m * m * (3 - 2 * m);
                        double rays = 0.30 + 0.16 * Math.Sin(t * 41 + 1) + 0.12 * Math.Sin(t * 97 + 2) + 0.20 * Math.Pow(Math.Max(0, Math.Sin(t * 23)), 14) + 0.45 * Math.Pow(Math.Max(0, Math.Sin(t * 31 + 0.6)), 60);
                        double a = edge * Math.Max(0.06, rays) * (0.45 + 0.75 * Math.Exp(-d / 900));
                        r += a * (Spectrum[k][0] * (1 - m) + Spectrum[k + 1][0] * m);
                        g += a * (Spectrum[k][1] * (1 - m) + Spectrum[k + 1][1] * m);
                        b += a * (Spectrum[k][2] * (1 - m) + Spectrum[k + 1][2] * m);
                    }
                }
                foreach (var s in stars)
                {
                    double sx = x - s[0], sy = y - s[1];
                    if (sx > 5 || sx < -5 || sy > 5 || sy < -5) continue;
                    double a = s[3] * Math.Exp(-(sx * sx + sy * sy) / (s[2] * s[2]));
                    r += 150 * a; g += 225 * a; b += 255 * a;
                }
                double v = 1 - 0.38 * Smooth(0.75, 1.25, Math.Sqrt(dx * dx / 921600 + dy * dy / 291600));
                double n = rnd.NextDouble() - 0.5 + rnd.NextDouble() - 0.5;   // dither: no visible bands
                row[pxi * 3] = Clip(b * v + n); row[pxi * 3 + 1] = Clip(g * v + n); row[pxi * 3 + 2] = Clip(r * v + n);
            }
            Marshal.Copy(row, 0, new IntPtr(data.Scan0.ToInt64() + (long)py * data.Stride), data.Stride);
        }
        bmp.UnlockBits(data);
        return bmp;
    }
    static byte Clip(double c) { c = c > 190 ? 190 + 65 * (1 - Math.Exp(-(c - 190) / 65)) : c; return (byte)Math.Max(0, Math.Min(255, c + 0.5)); }
}
'@
}
$bmp = [OpTicXSetupArt]::Draw($Width, $Height)
$mark = [Drawing.Image]::FromFile($Logo)
$g = [Drawing.Graphics]::FromImage($bmp); $g.InterpolationMode = 'HighQualityBicubic'
$at = [int]($Height * 0.055); $lh = [int]($Height * 0.062)
$g.DrawImage($mark, $at, $at, [int]($lh * $mark.Width / $mark.Height), $lh)
$g.Dispose(); $mark.Dispose()
foreach ($file in $Replace) {
    if (Test-Path -LiteralPath $file) {
        # Windows' own files belong to TrustedInstaller.
        & takeown.exe /F $file /A | Out-Null
        & icacls.exe $file /grant '*S-1-5-32-544:F' | Out-Null
    }
    $format = if ($file -like '*.jpg') { [Drawing.Imaging.ImageFormat]::Jpeg } else { [Drawing.Imaging.ImageFormat]::Bmp }
    $ms = New-Object IO.MemoryStream; $bmp.Save($ms, $format)
    [IO.File]::WriteAllBytes($file, $ms.ToArray()); $ms.Dispose()
}
$bmp.Dispose()
