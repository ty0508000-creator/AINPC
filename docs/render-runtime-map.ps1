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
$runtime = Join-Path $PSScriptRoot '../Assets/Game/Scripts/Runtime'
$counts = @{}
Get-ChildItem $runtime -Directory | ForEach-Object {
    $counts[$_.Name] = @(Get-ChildItem $_.FullName -Filter '*.cs' -Recurse -File).Count
}
$total = ($counts.Values | Measure-Object -Sum).Sum
function Node($key,$title,$detail,$x,$y,$accent) {
    Fill '#1B293D' $x $y 270 88
    Fill $accent $x $y 4 88
    Label $title ($x+15) ($y+9) 22 '#F1F5FF'
    Label $detail ($x+15) ($y+43) 16 '#B9C9DD'
    Label "$($counts[$key])개" ($x+206) ($y+10) 15 $accent
}
$blue='#86AEDE'; $gold='#F4BB76'; $green='#7DD5B5'
$g.Clear((Color '#101A2B'))
Label '심마록  /  UNITY RUNTIME' 46 27 18 $blue
Label '게임 시스템 전체 지도' 42 55 44 '#F1F5FF'
Label "런타임 $($counts.Count)개 시스템 · C# 파일 ${total}개" 45 119 22 '#B9C9DD'
Fill '#131F32' 44 174 1240 660
Fill '#18253A' 1302 174 333 660

Edge @(190,273,190,487) $blue
Edge @(325,249,360,249,360,394,1135,394,1135,419) $blue
Edge @(530,275,530,419) $green
Edge @(665,229,735,229) $green
Edge @(395,456,350,456,350,533,325,533) $gold
Edge @(870,505,870,674) $blue
Edge @(974,507,974,548,1055,548,1055,507) $blue
Edge @(1145,505,1145,674) $green
Edge @(190,675,190,575) $blue
Edge @(325,526,395,526,395,719) $blue

Node 'Presentation' '화면·연출' 'RpgUI · QuestNavigationHUD' 55 185 $blue
Node 'Dialogue' '대화·모델' 'InnerVoiceManager · LLMAgent' 395 185 $green
Node 'Memory' '기억' 'MemoryManager · 기억 검색' 735 185 $green
Node 'Player' '플레이어' 'PlayerStats · Player_Attack' 55 487 $blue
Node 'Control' '조작권·이동' 'EmotionSystem · ControlManager' 395 419 $gold
Node 'Enemies' '적·보스' 'MonsterBase · AshKingBoss' 715 419 $blue
Node 'Quests' '퀘스트' 'QuestManager · HubStoryActor' 1000 419 $green
Node 'Progression' '성장·무공' 'RpgSkillController · 스킬 정의' 55 675 $blue
Node 'Inventory' '인벤토리·장비' 'PlayerInventory · ItemDrop' 395 675 $blue
Node 'Combat' '전투 공통' 'IDamageable · 피해 계약' 715 675 $blue
Node 'Persistence' '저장·연구 로그' 'SaveSystem · ResearchLog' 1000 675 $green

Label '주요 연결' 1322 204 25 '#F1F5FF'
Label "대화 → 기억 조회`n대화 → 감정 반영" 1323 267 19 $green
Label "감정·조작권 → 플레이어 전투`nAI 개입과 조작권 반환" 1323 368 19 $gold
Label "적 처치 → 퀘스트 진행`n퀘스트 → 통합 저장" 1323 478 19 $green
Label "플레이어 → 장비 조회`n무공 → 플레이어 피해 계산" 1323 588 19 $blue
Label '화살표는 주요 호출·이벤트 방향' 1323 750 16 '#B9C9DD'
Label '개수는 시스템별 .cs 파일 수' 1323 780 16 '#B9C9DD'
Label '범위  Assets/Game/Scripts/Runtime  ·  소스 코드에서 확인한 대표 연결' 45 866 19 '#B9C9DD'
try { $image.Save((Join-Path $PSScriptRoot 'runtime-system-map.png'),[Drawing.Imaging.ImageFormat]::Png) }
finally { $g.Dispose(); $image.Dispose() }
