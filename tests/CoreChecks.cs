using System;
using System.IO;
using System.Linq;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using RightSideUp;

using Turns = System.Collections.Generic.Dictionary<int, int>;

var angles = new Turns();
ViewMath.Turn(angles, 1, -1);
Check(angles[1] == 3, "Left should save as three clockwise turns");
ViewMath.Turn(angles, 1, 1);
Check(angles.Count == 0, "Opposite turns should cancel");
for (int i = 0; i < 4; i++) ViewMath.Turn(angles, 2, 1);
Check(angles.Count == 0, "Four turns should clear Save");
Check(ViewMath.Scale(Fit.Page, 2, 600, 800, 1048, 848, 17) == 1, "Page fit");
Check(ViewMath.Scale(Fit.Width, 2, 600, 800, 665, 648, 17) == 1, "Fit width with scrollbar");
Check(ViewMath.Scale(Fit.Custom, 8, 600, 800, 1048, 848, 17) == 6, "Zoom limit");
Check(ViewMath.RasterWidth(600, 800, 2) == 1200, "High DPI");
Check(ViewMath.RasterWidth(4000, 8000, 6) <= 2000, "Raster budget");
Console.WriteLine("PASS: zoom, DPI, raster budget, fit modes and rotation state.");

var folder = Directory.CreateTempSubdirectory("RightSideUp-");
string InFolder(string name) => Path.Combine(folder.FullName, name);
var input = InFolder("résumé and scans.pdf");
var output = InFolder("corrected.pdf");
var changes = new Turns { [0] = 1, [1] = -1, [2] = 6, [3] = -5 };

try
{
    using (var document = new PdfDocument())
    {
        foreach (var rotation in new[] { 270, 0, 90, 180, 90 })
            document.AddPage().Rotate = rotation;
        document.Pages[2].Elements.SetString("/TestMarker", "third");
        document.Save(input);
    }
    if (args.Length == 2)
        PdfCopy.Save(args[0], args[1], new Turns { [1] = 1 });
    var original = File.ReadAllBytes(input);
    PdfCopy.Save(input, output, changes);
    using (var result = PdfReader.Open(output, PdfDocumentOpenMode.Import))
    {
        Check(result.PageCount == 5, "Wrong page count");
        var expected = new[] { 0, 270, 270, 90, 90 };
        for (var i = 0; i < expected.Length; i++)
            Check(result.Pages[i].Rotate == expected[i], $"Wrong rotation on page {i + 1}");
        Check(result.Pages[2].Elements.GetString("/TestMarker") == "third", "Lost page data");
    }

    var inherited = InFolder("inherited.pdf");
    using (var nested = new PdfDocument())
    {
        nested.AddPage();
        nested.AddPage();
        nested.Pages.Elements.SetInteger("/Rotate", 90);
        nested.Save(inherited);
    }
    var adjusted = InFolder("adjusted.pdf");
    PdfCopy.Save(inherited, adjusted, new Turns { [0] = -1 });
    using (var fixedDoc = PdfReader.Open(adjusted, PdfDocumentOpenMode.Import))
    {
        Check(fixedDoc.Pages[0].Rotate == 0 && fixedDoc.Pages[1].Rotate == 90,
              "Lost rotation inherited from the parent page tree");
    }

    var saved = File.ReadAllBytes(output);
    Reject<IOException>(() => PdfCopy.Save(input, output, changes));
    Reject<IOException>(() => PdfCopy.Save(input, input, changes));
    Check(File.ReadAllBytes(output).SequenceEqual(saved), "Overwrote a prior copy");

    var rejected = InFolder("rejected.pdf");
    foreach (var invalid in new[] { -1, 5 })
        Reject<InvalidDataException>(() => PdfCopy.Save(input, rejected, new Turns { [invalid] = 1 }));

    // Force a failure at the final move after the temporary PDF has been written.
    Directory.CreateDirectory(InFolder("folder.pdf"));
    var before = Directory.GetFiles(folder.FullName).Length;
    try
    {
        PdfCopy.Save(input, InFolder("folder.pdf"), changes);
        throw new InvalidOperationException("Saved a file over a directory");
    }
    catch (IOException) { }
    catch (UnauthorizedAccessException) { }
    Check(Directory.GetFiles(folder.FullName).Length == before, "Left a partial file behind");

    var protectedFile = InFolder("protected.pdf");
    using (var protectedPdf = new PdfDocument())
    {
        protectedPdf.AddPage();
        protectedPdf.SecuritySettings.UserPassword = "fixture";
        protectedPdf.Save(protectedFile);
    }
    Reject<PdfReaderException>(() => PdfCopy.Save(protectedFile, rejected, new Turns { [0] = 1 }));

    var signature = InFolder("signature-field.pdf");
    using (var signedPdf = new PdfDocument())
    {
        var field = new PdfDictionary(signedPdf);
        field.Elements.SetName("/FT", "/Sig");
        signedPdf.Internals.AddObject(field);
        signedPdf.AddPage().Elements["/TestField"] = field.Reference!;
        signedPdf.Save(signature);
    }
    Reject<NotSupportedException>(() => PdfCopy.Save(signature, rejected, new Turns { [0] = 1 }));

    Check(!File.Exists(rejected), "Created output on failure");
    Check(File.ReadAllBytes(input).SequenceEqual(original), "Changed the source file");
    Console.WriteLine("PASS: rotations, page data, source integrity, collisions, cleanup, protected files.");
}
finally
{
    folder.Delete(recursive: true);
}

static void Check(bool passed, string message)
{
    if (!passed) throw new InvalidOperationException(message);
}

static void Reject<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}");
}
