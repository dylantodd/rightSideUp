using System;
using System.Collections.Generic;
using System.IO;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace RightSideUp;

internal static class PdfCopy
{
    // Page indices are zero-based. One positive turn means 90° clockwise
    // relative to the orientation already stored in the document.
    public static void Save(string sourcePath, string outputPath, IReadOnlyDictionary<int, int> turns)
    {
        var destination = Path.GetFullPath(outputPath);
        if (File.Exists(destination))
            throw new IOException("Choose a new file name. Existing PDFs are never replaced.");

        using var source = File.OpenRead(sourcePath);
        using var pdf = PdfReader.Open(source, PdfDocumentOpenMode.Modify);
        if (pdf.SecuritySettings.IsEncrypted || HasSignature(pdf))
            throw new NotSupportedException("Protected or signed PDFs can only be viewed.");

        foreach (var change in turns)
        {
            if (change.Key < 0 || change.Key >= pdf.PageCount)
                throw new InvalidDataException("A page is missing. Reopen the original PDF and try again.");

            var page = pdf.Pages[change.Key];
            var degrees = page.Rotate % 360 + (change.Value % 4) * 90;
            page.Rotate = (degrees % 360 + 360) % 360;
        }

        // Publish only a completed file. File.Move also refuses to replace a
        // destination created after the initial check (e.g. by another window).
        var temporary = Path.Combine(Path.GetDirectoryName(destination)!, Path.GetRandomFileName());
        var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        try
        {
            using (file)
                pdf.Save(file, false);
            File.Move(temporary, destination);
        }
        catch
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    // Rewriting a PDF invalidates digital signatures. Reject signature dictionaries
    // and signature fields, including those in compressed object streams.
    private static bool HasSignature(PdfDocument pdf)
    {
        foreach (var item in pdf.Internals.GetAllObjects())
        {
            if (item is not PdfDictionary dictionary) continue;
            var keys = dictionary.Elements;
            if (keys.ContainsKey("/ByteRange") || keys.GetName("/FT") == "/Sig" ||
                keys.GetName("/Type") is "/Sig" or "/DocTimeStamp") return true;
        }
        return false;
    }
}
