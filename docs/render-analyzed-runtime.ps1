Add-Type -AssemblyName System.Drawing
$image = [Drawing.Bitmap]::new(1680, 940)
$g = [Drawing.Graphics]::FromImage($image)
$g.SmoothingMode = 'AntiAlias'
$g.TextRenderingHint = 'AntiAliasGridFit'
function Color($hex) { [Drawing.ColorTranslator]::FromHtml($hex) }
function Fill($hex,$x,$y,$w,$h) {
    $brush = [Drawing.SolidBrush]::new((Color $hex))
    try { $g.FillRectangle($brush,$x,$y,$w,$h) } finally { $brush.Dispose() }
}
function Label($value,$x,$y,$size,$hex) {
    $font = [Drawing.Font]::new('Malgun Gothic',$size,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
    $brush = [Drawing.SolidBrush]::new((Color $hex))
    try { $g.DrawString($value,$font,$brush,[single]$x,[single]$y) }
    finally { $brush.Dispose(); $font.Dispose() }
}
function Edge($points,$hex) {
    $pen = [Drawing.Pen]::new((Color $hex),2.5)
    $cap = [Drawing.Drawing2D.AdjustableArrowCap]::new(4,5)
    $pen.CustomEndCap = $cap
    $vertices = for ($i=0; $i -lt $points.Count; $i+=2) {
        [Drawing.PointF]::new($points[$i],$points[$i+1])
    }
    try { $g.DrawLines($pen,[Drawing.PointF[]]$vertices) }
    finally { $pen.Dispose(); $cap.Dispose() }
}

$rows = Get-Content (Join-Path $PSScriptRoot '../VerificationResults/runtime-graph.tsv') | ForEach-Object { ,($_ -split "`t") }
$types = @($rows | Where-Object { $_[0] -eq 'type' })
$edges = @($rows | Where-Object { $_[0] -eq 'edge' })
$cycles = @($rows | Where-Object { $_[0] -eq 'cycle' })
$systems = @($types | ForEach-Object { $_[1] } | Sort-Object -Unique)
$links = @($edges | Where-Object { $_[1] -ne $_[2] } | Group-Object { $_[1] + '|' + $_[2] })
$points = @{}
$g.Clear((Color '#101A2B'))
Label '심마록 · 런타임 의존성 분석' 44 36 40 '#F1F5FF'
Label '컴파일된 타입과 IL 참조 · 시스템별 집계' 46 94 21 '#ADC2DC'
Fill '#162338' 1180 145 455 730
for ($i=0; $i -lt $systems.Count; $i++) {
    $a = 2*[Math]::PI*$i/$systems.Count - [Math]::PI/2
    $points[$systems[$i]] = @((590+480*[Math]::Cos($a)), (520+315*[Math]::Sin($a)))
}
foreach ($link in $links | Sort-Object Count) {
    $from,$to = $link.Name -split '\|'
    $x,$y = $points[$from]; $tx,$ty = $points[$to]
    $dx=$tx-$x; $dy=$ty-$y; $len=[Math]::Sqrt($dx*$dx+$dy*$dy)
    $ux=$dx/$len; $uy=$dy/$len
    $inset=1/[Math]::Max([Math]::Abs($ux)/77,[Math]::Abs($uy)/28)
    $color = if ($links.Name -contains "$to|$from") {'#A05261'} else {'#516F96'}
    $sx=$x+$ux*$inset-$uy*5; $sy=$y+$uy*$inset+$ux*5
    $ex=$tx-$ux*$inset-$uy*5; $ey=$ty-$uy*$inset+$ux*5
    Edge @($sx,$sy,$ex,$ey) $color
    if ($link.Count -ge 5) {
        $bx=$sx+($ex-$sx)*.69; $by=$sy+($ey-$sy)*.69
        Fill '#172438' ($bx-2) ($by-2) 28 20
        Label "$($link.Count)" $bx $by 14 '#E3ECFA'
    }
}
foreach ($system in $systems) {
    $x,$y=$points[$system]
    Fill '#223653' ($x-78) ($y-28) 156 56
    Label $system ($x-68) ($y-24) 17 '#F1F5FF'
    $count=@($types | Where-Object { $_[1] -eq $system }).Count
    Label "$count 타입" ($x-68) ($y+1) 15 '#A5BFDD'
}
Label '분석 요약' 1204 165 26 '#F1F5FF'
Label "타입  $($types.Count)     연결  $($edges.Count)" 1204 212 22 '#D8E5F7'
Label "시스템  $($systems.Count)     순환 묶음  $($cycles.Count)" 1204 246 22 '#D8E5F7'
Label '시스템 간 연결 상위' 1204 316 24 '#F1F5FF'
$y=365
foreach ($link in $links | Sort-Object Count -Descending | Select-Object -First 8) {
    Label ($link.Name.Replace('|',' → ')) 1204 $y 19 '#ADC2DC'
    Label "$($link.Count)" 1560 $y 19 '#F1F5FF'
    $y+=35
}
Label '참조가 많은 타입 · 유출 기준' 1204 661 21 '#F1F5FF'
$y=702
foreach ($entry in $edges | Group-Object { $_[3] } | Sort-Object Count -Descending | Select-Object -First 4) {
    Label $entry.Name 1204 $y 17 '#ADC2DC'
    Label "$($entry.Count)" 1560 $y 17 '#F1F5FF'
    $y+=32
}
Label '파랑  단방향    붉은색  양방향    선 위 숫자  고유 타입 쌍 5개 이상' 45 894 17 '#B9C9DD'
try { $image.Save((Join-Path $PSScriptRoot 'runtime-dependency-analysis.png'),[Drawing.Imaging.ImageFormat]::Png) }
finally { $g.Dispose(); $image.Dispose() }
