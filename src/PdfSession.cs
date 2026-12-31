using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace RightSideUp;

// A read-only stream keeps the file stable while the viewer and the copy writer use it.
internal sealed class PdfSession : IDisposable
{
    private readonly IRandomAccessStream stream;
    private readonly PdfDocument document;
    public string FilePath { get; }
    public int Count => checked((int)document.PageCount);

    private PdfSession(string path, IRandomAccessStream source, PdfDocument pdf)
    {
        FilePath = path;
        stream = source;
        document = pdf;
    }

    public static async Task<PdfSession> OpenAsync(string path)
    {
        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
        var source = await file.OpenAsync(FileAccessMode.Read, StorageOpenOptions.AllowOnlyReaders);
        try
        {
            var pdf = await PdfDocument.LoadFromStreamAsync(source);
            if (pdf.PageCount == 0) throw new InvalidDataException("This PDF has no pages.");
            return new PdfSession(file.Path, source, pdf);
        }
        catch
        {
            source.Dispose();
            throw;
        }
    }

    public PdfPage Page(int index) => document.GetPage((uint)index);

    public static async Task<BitmapSource> RenderAsync(PdfPage page, uint width, int turns)
    {
        using var output = new InMemoryRandomAccessStream();
        await page.RenderToStreamAsync(output, new PdfPageRenderOptions { DestinationWidth = width });
        output.Seek(0);
        using var reader = output.AsStreamForRead();
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.Rotation = (Rotation)turns;
        image.StreamSource = reader;
        image.EndInit();
        image.Freeze();
        return image;
    }

    public void Dispose() => stream.Dispose();
}
