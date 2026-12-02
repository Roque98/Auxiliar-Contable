using System;
using SkiaSharp;

namespace AuxiliarContable.Carpeta;

/// <summary>
/// Deja una foto de ticket o de captura lista para imprimir en la carpeta: la endereza según la orientación de la
/// cámara (EXIF), la achica a un tamaño de impresión, le estira el contraste (lo gris y deslavado sale más negro sobre
/// blanco) y, si está borrosa, le da nitidez. No cambia lo que dice: lo que no se lee no se inventa. El original queda
/// intacto en la bóveda; la hoja dice que la imagen se ajustó.
/// </summary>
public static class MejoraDeImagen
{
    /// <summary>El lado mayor: de sobra para una hoja carta a 200 ppp.</summary>
    public const int MaxLado = 2200;

    /// <summary>Bajo esto (varianza del laplaciano en grises), la foto se considera borrosa.</summary>
    public const double UmbralDeBorrosa = 120;

    /// <param name="Jpeg">La imagen lista para la hoja.</param>
    /// <param name="Ajustada">Se le cambió contraste o nitidez (la hoja lo dice).</param>
    /// <param name="Borrosa">Estaba borrosa (se le dio más nitidez).</param>
    public sealed record Resultado(byte[] Jpeg, bool Ajustada, bool Borrosa);

    /// <summary>Null si no es una imagen que se pueda leer (HEIC, dañada…).</summary>
    public static Resultado? Mejorar(byte[] original)
    {
        try
        {
            using var codec = SKCodec.Create(new SKMemoryStream(original));
            if (codec is null)
            {
                return null;
            }

            using var crudo = SKBitmap.Decode(codec);
            if (crudo is null)
            {
                return null;
            }

            using var derecho = Enderezar(crudo, codec.EncodedOrigin);
            using var chico = Achicar(derecho);

            var (bajo, alto) = Extremos(chico);
            var borrosa = Nitidez(chico) < UmbralDeBorrosa;
            var estirar = alto - bajo > 30 && (bajo > 12 || alto < 243);

            using var lienzo = new SKBitmap(chico.Width, chico.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
            using (var c = new SKCanvas(lienzo))
            {
                c.Clear(SKColors.White);
                using var pintura = new SKPaint();
                if (estirar)
                {
                    var k = 255f / (alto - bajo);
                    var o = -bajo * k / 255f;
                    pintura.ColorFilter = SKColorFilter.CreateColorMatrix(
                    [
                        k, 0, 0, 0, o,
                        0, k, 0, 0, o,
                        0, 0, k, 0, o,
                        0, 0, 0, 1, 0,
                    ]);
                }

                var fuerza = borrosa ? 0.9f : 0.35f;
                pintura.ImageFilter = SKImageFilter.CreateMatrixConvolution(new SKSizeI(3, 3),
                    [0, -fuerza, 0, -fuerza, 1 + 4 * fuerza, -fuerza, 0, -fuerza, 0], 1f, 0f, new SKPointI(1, 1), SKShaderTileMode.Clamp, false);
                c.DrawBitmap(chico, 0, 0, pintura);
            }

            using var imagen = SKImage.FromBitmap(lienzo);
            using var datos = imagen.Encode(SKEncodedImageFormat.Jpeg, 85);
            return new Resultado(datos.ToArray(), Ajustada: estirar || borrosa, Borrosa: borrosa);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static SKBitmap Enderezar(SKBitmap b, SKEncodedOrigin origen)
    {
        if (origen is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
        {
            return b.Copy();
        }

        var girada = origen is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var r = new SKBitmap(girada ? b.Height : b.Width, girada ? b.Width : b.Height);
        using var c = new SKCanvas(r);
        switch (origen)
        {
            case SKEncodedOrigin.TopRight: c.Scale(-1, 1, b.Width / 2f, 0); break;
            case SKEncodedOrigin.BottomRight: c.RotateDegrees(180, b.Width / 2f, b.Height / 2f); break;
            case SKEncodedOrigin.BottomLeft: c.Scale(1, -1, 0, b.Height / 2f); break;
            case SKEncodedOrigin.LeftTop: c.RotateDegrees(90); c.Scale(1, -1); break;
            case SKEncodedOrigin.RightTop: c.Translate(r.Width, 0); c.RotateDegrees(90); break;
            case SKEncodedOrigin.RightBottom: c.Translate(r.Width, r.Height); c.RotateDegrees(90); c.Scale(-1, 1); break;
            case SKEncodedOrigin.LeftBottom: c.Translate(0, r.Height); c.RotateDegrees(270); break;
        }

        c.DrawBitmap(b, 0, 0);
        return r;
    }

    private static SKBitmap Achicar(SKBitmap b)
    {
        var lado = Math.Max(b.Width, b.Height);
        if (lado <= MaxLado)
        {
            return b.Copy();
        }

        var f = (double)MaxLado / lado;
        return b.Resize(new SKImageInfo((int)(b.Width * f), (int)(b.Height * f)), new SKSamplingOptions(SKCubicResampler.Mitchell));
    }

    private static int Gris(SKColor c) => (c.Red * 299 + c.Green * 587 + c.Blue * 114) / 1000;

    /// <summary>Los percentiles 1 y 99 de la luminosidad (sobre una muestra de pixeles).</summary>
    internal static (int Bajo, int Alto) Extremos(SKBitmap b)
    {
        var hist = new int[256];
        var paso = Math.Max(1, (int)Math.Sqrt((double)b.Width * b.Height / 250_000));
        var n = 0;
        for (var y = 0; y < b.Height; y += paso)
        {
            for (var x = 0; x < b.Width; x += paso)
            {
                hist[Gris(b.GetPixel(x, y))]++;
                n++;
            }
        }

        int Percentil(double p)
        {
            var meta = n * p;
            var acum = 0;
            for (var i = 0; i < 256; i++)
            {
                acum += hist[i];
                if (acum >= meta)
                {
                    return i;
                }
            }

            return 255;
        }

        return (Percentil(0.01), Percentil(0.99));
    }

    /// <summary>La varianza del laplaciano en grises: baja = borrosa.</summary>
    internal static double Nitidez(SKBitmap b)
    {
        var paso = Math.Max(1, Math.Max(b.Width, b.Height) / 800);
        var w = b.Width / paso;
        var h = b.Height / paso;
        if (w < 3 || h < 3)
        {
            return double.MaxValue;
        }

        var g = new int[w, h];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                g[x, y] = Gris(b.GetPixel(x * paso, y * paso));
            }
        }

        double suma = 0, suma2 = 0;
        var n = 0;
        for (var y = 1; y < h - 1; y++)
        {
            for (var x = 1; x < w - 1; x++)
            {
                double l = g[x - 1, y] + g[x + 1, y] + g[x, y - 1] + g[x, y + 1] - 4 * g[x, y];
                suma += l;
                suma2 += l * l;
                n++;
            }
        }

        var media = suma / n;
        return suma2 / n - media * media;
    }
}
