# Small local PDF for smoke testing. Page 2 is a quarter turn left.
param([Parameter(Mandatory)][string]$Path)
$ErrorActionPreference = 'Stop'

function New-PageStream($title, $page, $note) {
    # All text and drawing operators are ASCII so character counts are byte offsets.
    $content = @"
.995 .986 .957 rg 0 0 540 680 re f
.075 .45 .41 rg
40 626 m 49 642 l 58 626 l f 48 622 2 6 re f
BT /Bold 10 Tf 1.6 Tc 67 628 Td (FIELD NOTES) Tj ET
BT /Bold 10 Tf 433 628 Td (0$page / 02) Tj ET
.10 .21 .20 rg
BT /Serif 44 Tf 0 Tc 40 556 Td ($title) Tj ET
BT /Body 13 Tf 40 529 Td ($note) Tj ET
q 40 188 460 300 re W n
.88 .92 .86 rg 40 188 460 300 re f
.94 .65 .31 rg
421 414 m 421 436 403 454 381 454 c 359 454 341 436 341 414 c
341 392 359 374 381 374 c 403 374 421 392 421 414 c f
.54 .72 .66 rg
40 354 m 140 429 l 177 402 l 243 459 l 326 383 l 344 390 l 430 333 l 40 309 l f
.995 .986 .957 rg 205 426 m 243 459 l 282 423 l 249 435 l 241 429 l 233 438 l f
.24 .57 .52 rg
40 406 m 113 367 l 174 409 l 314 326 l 421 375 l 500 423 l 500 310 l 40 310 l f
.64 .80 .73 rg 40 188 460 134 re f
.075 .45 .41 rg
40 375 m 248 322 l 40 322 l f 500 386 m 320 322 l 500 322 l f
.995 .986 .957 rg 297 302 112 2 re f 205 278 110 2 re f 336 270 62 2 re f
.10 .21 .20 rg
40 267 m 203 230 l 280 188 l 40 188 l f
94 402 m 69 338 l 80 338 l 60 302 l 73 302 l 48 259 l 140 259 l
115 302 l 128 302 l 108 338 l 119 338 l f 90 248 8 30 re f
159 331 m 141 285 l 149 285 l 129 248 l 189 248 l 169 285 l 177 285 l f
156 230 6 30 re f 500 221 m 390 188 l 500 188 l f Q
BT /Serif 24 Tf 40 135 Td (On the trail) Tj ET
BT /Body 13 Tf 20 TL 40 105 Td
(At the fork, keep left through the pines. The path opens onto a granite) Tj T*
(ledge just above the water. Follow the shoreline back to the footbridge.) Tj ET
.075 .45 .41 rg 40 42 460 1 re f
"@
    return "<< /Length $($content.Length) >>`nstream`n$content`nendstream"
}

$fonts = '/Resources << /Font << /Serif 7 0 R /Body 8 0 R /Bold 9 0 R >> >>'
$objects = @(
    '<< /Type /Catalog /Pages 2 0 R >>'
    "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 /MediaBox [0 0 540 680] $fonts >>"
    '<< /Type /Page /Parent 2 0 R /Contents 5 0 R >>'
    '<< /Type /Page /Parent 2 0 R /Contents 6 0 R /Rotate 270 >>'
    (New-PageStream 'Pine Ridge' 1 '4.5 miles round trip    /    920 ft elevation gain')
    (New-PageStream 'Stillwater Lake' 2 '2.8 miles round trip    /    370 ft elevation gain')
    '<< /Type /Font /Subtype /Type1 /BaseFont /Times-Roman >>'
    '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>'
    '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>'
)
$pdf = "%PDF-1.4`n"
$count = $objects.Count + 1
$xref = "xref`n0 $count`n0000000000 65535 f `n"
for ($i = 1; $i -lt $count; $i++) {
    $xref += "$($pdf.Length.ToString('D10')) 00000 n `n"
    $pdf += "$i 0 obj`n$($objects[$i - 1])`nendobj`n"
}
$pdf += "$xref" + "trailer`n<< /Root 1 0 R /Size $count >>`nstartxref`n$($pdf.Length)`n%%EOF`n"
[IO.File]::WriteAllText($Path, $pdf, [Text.Encoding]::ASCII)
