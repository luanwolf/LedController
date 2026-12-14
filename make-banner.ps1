# Gera assets/banner.png do README: icone do app, nome e uma linha sobre o que ele faz. Salvo em UTF-8 com BOM por causa dos acentos.
Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
$w = 1040; $h = 300
$bmp = New-Object System.Drawing.Bitmap $w, $h
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.InterpolationMode = 'HighQualityBicubic'
function Col([string]$hex, [int]$a = 255) { [System.Drawing.Color]::FromArgb($a, [System.Drawing.ColorTranslator]::FromHtml($hex)) }

$card = New-Object System.Drawing.Drawing2D.GraphicsPath
$card.AddArc(0, 0, 56, 56, 180, 90); $card.AddArc($w - 56, 0, 56, 56, 270, 90)
$card.AddArc($w - 56, $h - 56, 56, 56, 0, 90); $card.AddArc(0, $h - 56, 56, 56, 90, 90); $card.CloseFigure()
$g.FillPath((New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, 0), (New-Object System.Drawing.Point $w, $h), (Col '#23232B'), (Col '#121216')), $card)
$glow = New-Object System.Drawing.Drawing2D.GraphicsPath; $glow.AddEllipse(-60, -90, 460, 480)
$pb = New-Object System.Drawing.Drawing2D.PathGradientBrush $glow
$pb.CenterColor = Col '#00D0FF' 80; $pb.SurroundColors = @((Col '#00D0FF' 0))
$g.SetClip($card); $g.FillPath($pb, $glow); $g.ResetClip()

# O quadro de 256 px do .ico e um PNG inteiro: le direto do arquivo.
$ico = [IO.File]::ReadAllBytes("$PSScriptRoot\app.ico")
for ($i = 6; $ico[$i] -ne 0; $i += 16) { }
$png = New-Object IO.MemoryStream ($ico, [BitConverter]::ToInt32($ico, $i + 12), [BitConverter]::ToInt32($ico, $i + 8))
$g.DrawImage([System.Drawing.Image]::FromStream($png), 54, 50, 200, 200)

$white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
$g.DrawString('LED Controller', (New-Object System.Drawing.Font 'Segoe UI Variable Display Semibold', 50), $white, 286, 74)
$g.DrawString("Cor e efeito dos LEDs das memórias e do teclado,`nsem o programa do fabricante", (New-Object System.Drawing.Font 'Segoe UI Variable Text', 17), (New-Object System.Drawing.SolidBrush (Col '#BFC4CF')), 293, 160)
New-Item -ItemType Directory -Force "$PSScriptRoot\assets" | Out-Null
$bmp.Save("$PSScriptRoot\assets\banner.png", [System.Drawing.Imaging.ImageFormat]::Png)
