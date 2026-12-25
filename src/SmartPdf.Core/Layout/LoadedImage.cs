using SmartPdf.Core.Content;
using SmartPdf.Core.Document;
using SmartPdf.Core.Imaging;

namespace SmartPdf.Core.Layout;

/// <summary>An image resource that can be painted: a raster image or a vector graphic.</summary>
internal sealed class LoadedImage
{
    // A pixel of a raster image is 1/96 inch, as in CSS.
    private const double PointsPerPixel = 0.75;

    private readonly RasterImage? _raster;
    private readonly IVectorGraphic? _vector;

    internal LoadedImage(RasterImage raster)
    {
        _raster = raster;
        Width = raster.DisplayWidth * PointsPerPixel;
        Height = raster.DisplayHeight * PointsPerPixel;
    }

    internal LoadedImage(IVectorGraphic vector)
    {
        _vector = vector;
        Width = vector.Width;
        Height = vector.Height;
    }

    /// <summary>Gets the natural width in points.</summary>
    internal double Width { get; }

    /// <summary>Gets the natural height in points.</summary>
    internal double Height { get; }

    /// <summary>Paints the image into the box given by its lower left corner and size.</summary>
    internal void Draw(DocumentBuilder document, DocumentPage page, double x, double y, double width, double height)
    {
        if (_raster is not null)
        {
            page.DrawImage(_raster, x, y, width, height);
        }
        else
        {
            page.DrawForm(document.AddForm(_vector!), x, y, width, height);
        }
    }
}
