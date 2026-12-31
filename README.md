# RightSideUp

A small, free PDF viewer for Windows. Open a scan, turn the sideways page, and save a corrected copy. Leave the original alone.

![RightSideUp displaying the included Field Notes sample after a clockwise turn](docs/Reader.png)

## Try it

1. Open a successful [Windows build](https://github.com/dylantodd/rightSideUp/actions/workflows/windows.yml) while signed in to GitHub. Download **RightSideUp-Windows** under **Artifacts**.
2. Extract the entire ZIP to a folder you plan to keep. Run **RightSideUp.exe** from there. Keep its neighboring files together.
3. Drop **Field Notes.pdf** onto the window. Go to page 2 and press **]**. Choose **Save copy**. The new PDF opens on that page. Reopen the original to see that its second page is still sideways.

The preview targets Windows 10 version 2004 or later and Windows 11 with .NET Framework 4.8 or newer. It is unsigned. There is no installer or automatic update service.

To try it with a real document, right-click a PDF in File Explorer, choose **Open with → Choose another app**, browse to **RightSideUp.exe** and select **Just once**. Choose **Always** when you want it to be your default. The viewer never changes file associations itself.

## Reading

| Task | Shortcut |
| --- | --- |
| Open a PDF | Ctrl+O or drop a file |
| Previous or next page | ← / → or Page Up / Page Down |
| Go to a page | Ctrl+G, type a number, Enter |
| First or last page | Home / End |
| Rotate this page left or right | [ / ] |
| Rotate every page | Shift plus either bracket or rotation button |
| Save a corrected copy | Ctrl+S |
| Fit page / actual size / fit width | Ctrl+0 / Ctrl+1 / Ctrl+2 |
| Zoom | + / − or Ctrl+mouse wheel |
| Pan a zoomed page | Click and drag |

The mouse wheel scrolls down a tall page and advances at the edge. The fit button switches between the whole page and the width of the window. The theme follows Windows at launch. The sun or moon button changes the interface for the session while keeping the document colors intact.

**Rotations are temporary until you save a copy.** Reset clears all turns. Closing the window or opening another document discards temporary turns without prompting. Saving writes a new file, preserves the page contents as PDF objects and refuses to replace an existing file.

<details>
<summary>See the dark theme with the page fitted to the window width</summary>

![RightSideUp in dark mode at fit width](docs/Reader-dark.png)

</details>

## Scope

This preview displays one page at a time. It has no text selection, search, printing, form editing or password prompt. Use another tool for documents that require signature verification or interactive forms. The writer rejects detected protected or signed PDFs. A malformed file or a format the writer cannot handle may still be readable.

The viewer uses Windows.Data.Pdf for display and the MIT edition of PDFsharp for writing. It reads the open file locally and keeps no recent-file database. There is no account, telemetry or upload code. Windows itself can remember files chosen in its dialogs.

## Build and check

With the .NET 10 SDK installed, run these commands in PowerShell at the repository root.

```powershell
./Build.ps1
dotnet run --project tests/CoreChecks.csproj -c Release
./tests/Smoke.ps1 -Exe ./artifacts/RightSideUp/RightSideUp.exe -Screenshot ./artifacts/Reader.png
```

The build creates `artifacts/RightSideUp-Windows.zip`. The core checks also run on Linux. The desktop test needs a Windows desktop session and uses a generated two-page sample. It checks rendering, navigation, rotation, reset, saving and reopening, and confirms the original file is unchanged.

## Keeping it small

A good addition starts with a real document and a repeated frustration. Describe the task, the shortest way it should work, and what it costs in extra controls, startup time and package size. Use a synthetic example when reporting bugs. Keep document handling local and the toolbar short.

[MIT license](LICENSE) · [Dependency notices](THIRD-PARTY-NOTICES.txt)
