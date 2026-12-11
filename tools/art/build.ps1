# Turns the pixel grids in the .txt files next to this script into the game's sprite PNGs.
# Each art pixel becomes 2x2 screen pixels, so 16 letters per board cell. Sprites get a dark
# outline around their shape unless their header says "flat".
#
# File format:
#   = name folder cellsWide cellsHigh [flat]   starts a sprite, saved to sprites/<folder>/<name>.png
#   @ x=rrggbb y=rrggbb                         colours for this sprite only, on top of the shared palette
#   rows of up to 16*cellsWide letters and up to 16*cellsHigh rows; "." is transparent, and short
#   rows or missing rows at the end are filled with "."
#   lines starting with # are comments
param([string]$Sheet = '', [string[]]$Only = @())
Add-Type -AssemblyName System.Drawing
$root = Split-Path (Split-Path $PSScriptRoot)
$outline = [Drawing.ColorTranslator]::FromHtml('#14101a')
# A Dictionary, because PowerShell hashtables ignore letter case
$shared = New-Object 'System.Collections.Generic.Dictionary[string,string]'
foreach ($pair in (Get-Content (Join-Path $PSScriptRoot 'palette.cfg') | Where-Object { $_ -match '=' -and -not $_.StartsWith('#') })) {
  foreach ($kv in $pair.Trim().Split(' ', [StringSplitOptions]::RemoveEmptyEntries)) { $p = $kv.Split('='); $shared[$p[0]] = $p[1] }
}
$sprites = @()
foreach ($file in (Get-ChildItem $PSScriptRoot -Filter *.txt | Sort-Object Name)) {
  $cur = $null; $n = 0
  foreach ($line in (Get-Content $file.FullName)) {
    $n++
    if ($line.StartsWith('#') -or $line.Trim() -eq '') { continue }
    if ($line.StartsWith('= ')) {
      $h = $line.Substring(2).Trim().Split(' ', [StringSplitOptions]::RemoveEmptyEntries)
      $cur = @{ Name = $h[0]; Dir = $h[1]; W = [int]$h[2]; H = [int]$h[3]; Flat = ($h -contains 'flat'); Rows = @(); Pal = @{}; File = $file.Name; Line = $n }
      $cur.Pal = New-Object 'System.Collections.Generic.Dictionary[string,string]'
      $sprites += $cur; continue
    }
    if ($line.StartsWith('@ ')) {
      foreach ($kv in $line.Substring(2).Trim().Split(' ', [StringSplitOptions]::RemoveEmptyEntries)) { $p = $kv.Split('='); $cur.Pal[$p[0]] = $p[1] }
      continue
    }
    $cur.Rows += $line.TrimEnd()
  }
}
if ($Only.Count -gt 0) { $sprites = @($sprites | Where-Object { $Only -contains $_.Name }) }
$errors = @()
$built = @()
foreach ($s in $sprites) {
  $w = 16 * $s.W; $h = 16 * $s.H
  if ($s.Rows.Count -gt $h) { $errors += "$($s.File):$($s.Line) $($s.Name): $($s.Rows.Count) rows, expected $h"; continue }
  while ($s.Rows.Count -lt $h) { $s.Rows += "" }
  $grid = New-Object 'object[,]' $w, $h
  $bad = $false
  for ($y = 0; $y -lt $h; $y++) {
    $row = $s.Rows[$y].PadRight($w, [char]46)
    if ($row.Length -ne $w) { $errors += "$($s.File) $($s.Name) row $($y): $($row.Length) letters, expected $w"; $bad = $true; break }
    for ($x = 0; $x -lt $w; $x++) {
      $ch = [string]$row[$x]
      if ($ch -eq '.') { continue }
      $hex = $null
      if ($s.Pal.ContainsKey($ch)) { $hex = $s.Pal[$ch] } elseif ($shared.ContainsKey($ch)) { $hex = $shared[$ch] }
      if ($null -eq $hex) { $errors += "$($s.Name) row $($y): unknown letter '$ch'"; $bad = $true; break }
      $grid[$x, $y] = [Drawing.ColorTranslator]::FromHtml('#' + $hex)
    }
    if ($bad) { break }
  }
  if ($bad) { continue }
  if (-not $s.Flat) {
    $line = New-Object 'bool[,]' $w, $h
    for ($y = 0; $y -lt $h; $y++) { for ($x = 0; $x -lt $w; $x++) {
      if ($null -ne $grid[$x, $y]) { continue }
      foreach ($d in @(@(1,0),@(-1,0),@(0,1),@(0,-1))) {
        $nx = $x + $d[0]; $ny = $y + $d[1]
        if ($nx -ge 0 -and $ny -ge 0 -and $nx -lt $w -and $ny -lt $h -and $null -ne $grid[$nx, $ny]) { $line[$x, $y] = $true; break }
      }
    } }
    for ($y = 0; $y -lt $h; $y++) { for ($x = 0; $x -lt $w; $x++) { if ($line[$x, $y]) { $grid[$x, $y] = $outline } } }
  }
  $bmp = New-Object Drawing.Bitmap (2 * $w), (2 * $h)
  for ($y = 0; $y -lt $h; $y++) { for ($x = 0; $x -lt $w; $x++) {
    $c = $grid[$x, $y]; if ($null -eq $c) { continue }
    $bmp.SetPixel(2 * $x, 2 * $y, $c); $bmp.SetPixel(2 * $x + 1, 2 * $y, $c); $bmp.SetPixel(2 * $x, 2 * $y + 1, $c); $bmp.SetPixel(2 * $x + 1, 2 * $y + 1, $c)
  } }
  $path = Join-Path $root "sprites\$($s.Dir)\$($s.Name).png"
  $bmp.Save($path, [Drawing.Imaging.ImageFormat]::Png)
  $built += @{ Bmp = $bmp; Name = $s.Name }
}
if ($Sheet -ne '' -and $built.Count -gt 0) {
  # Preview sheet: every sprite at 2x on a checkered board, 8 per row
  $cols = 8; $cell = 208
  $rows = [Math]::Ceiling($built.Count / $cols)
  $img = New-Object Drawing.Bitmap ($cols * $cell), ($rows * $cell)
  $g = [Drawing.Graphics]::FromImage($img); $g.Clear([Drawing.Color]::FromArgb(70, 110, 60))
  $g.InterpolationMode = 'NearestNeighbor'; $g.PixelOffsetMode = 'Half'
  $font = New-Object Drawing.Font 'Segoe UI', 9
  $i = 0
  foreach ($b in $built) {
    $cx = ($i % $cols) * $cell; $cy = [Math]::Floor($i / $cols) * $cell
    $alt = [Drawing.Brushes]::DarkOliveGreen
    for ($ty = 0; $ty -lt 6; $ty++) { for ($tx = 0; $tx -lt 6; $tx++) { if (($tx + $ty) % 2) { $g.FillRectangle($alt, $cx + 8 + $tx * 32, $cy + 8 + $ty * 32, 32, 32) } } }
    $sc = [Math]::Min(2, [Math]::Floor(192 / [Math]::Max($b.Bmp.Width, $b.Bmp.Height) * 2) / 2)
    if ($sc -lt 0.5) { $sc = 0.5 }
    $g.DrawImage($b.Bmp, $cx + 8, $cy + 8, $b.Bmp.Width * $sc, $b.Bmp.Height * $sc)
    $g.DrawString($b.Name, $font, [Drawing.Brushes]::White, $cx + 8, $cy + 190)
    $i++
  }
  $img.Save($Sheet)
}
foreach ($e in $errors) { Write-Output "ERROR $e" }
Write-Output "Built $($built.Count) of $($sprites.Count) sprites"
