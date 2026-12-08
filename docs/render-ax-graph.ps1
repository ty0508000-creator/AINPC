Add-Type -AssemblyName System.Drawing
$bitmap = [Drawing.Bitmap]::new(1600, 860)
$g = [Drawing.Graphics]::FromImage($bitmap)
$g.SmoothingMode = 'AntiAlias'
$g.TextRenderingHint = 'AntiAliasGridFit'
function Color($hex) { [Drawing.ColorTranslator]::FromHtml($hex) }
function Fill($hex,$x,$y,$w,$h) {
    $brush = [Drawing.SolidBrush]::new((Color $hex))
    $g.FillRectangle($brush,$x,$y,$w,$h)
    $brush.Dispose()
}
function Label($value,$x,$y,$size,$hex) {
    $font = [Drawing.Font]::new('Malgun Gothic',$size,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
    $brush = [Drawing.SolidBrush]::new((Color $hex))
    $g.DrawString($value,$font,$brush,[single]$x,[single]$y)
    $brush.Dispose()
    $font.Dispose()
}
function Node($name,$detail,$x,$y,$accent) {
    Fill '#18263B' $x $y 275 79
    Fill $accent $x $y 4 79
    Label $name ($x+15) ($y+10) 21 '#F1F5FF'
    Label $detail ($x+15) ($y+43) 16 '#B5C6DB'
}
function Arrow($x,$y,$toX,$toY,$eventEdge=$false) {
    $hex = if($eventEdge){'#FFBB72'}else{'#779BCD'}
    $pen = [Drawing.Pen]::new((Color $hex),2.5)
    $cap = [Drawing.Drawing2D.AdjustableArrowCap]::new(5,6)
    $pen.CustomEndCap = $cap
    $g.DrawLine($pen,[single]$x,[single]$y,[single]$toX,[single]$toY)
    $pen.Dispose()
    $cap.Dispose()
}
$g.Clear((Color '#0E1829'))
Label '심마록  /  인게임 AX' 47 30 19 '#81BAFF'
Label '클래스 의존성 그래프 + 런타임 연결 기록' 44 62 43 '#F1F5FF'
Label '대화와 기억이 감정에 반영되고, 조작권 전환을 거쳐 전투 행동으로 이어지는 흐름' 47 126 21 '#B5C6DB'
Fill '#111E31' 45 184 1015 585
Fill '#17243A' 1080 184 475 585
Label '핵심 클래스 연결' 65 201 24 '#E8F1FF'
Label '런타임 기록' 1104 201 24 '#E8F1FF'
Node 'InnerVoiceManager' '대화 흐름과 감정 반영' 65 265 '#79AFFF'
Node 'MemoryManager' '내면 기억 조회·저장' 400 250 '#79AFFF'
Node 'LLMAgent' '대사·발화 의도·강도 생성' 400 353 '#79AFFF'
Node 'LLMResponseParser' '모델 응답 구조 파싱' 400 456 '#79AFFF'
Node 'EmotionRules' '의도와 상황을 감정 변화로 환산' 400 559 '#79AFFF'
Node 'EmotionSystem' '감정 상태·개입·반환 판정' 65 662 '#77D7BB'
Node 'ControlManager' '조작권 전환 이벤트 중계' 765 662 '#FFBB72'
Node 'AIController' '성향별 이동·공격·후퇴' 765 512 '#FFBB72'
Node 'Player_Attack' '기본 공격과 돌진 실행' 765 362 '#FFBB72'
Arrow 340 278 399 278
Arrow 340 300 399 378
Arrow 340 321 399 482
Arrow 340 338 399 587
Arrow 198 344 198 661
Arrow 340 699 764 699 $true
Arrow 903 662 903 592 $true
Arrow 903 512 903 442
Label '감정 상태 반영' 208 536 17 '#B5C6DB'
Label '직접 호출' 55 793 17 '#779BCD'
Label '조작권 이벤트 전달' 157 793 17 '#FFBB72'
Label '코드 기반 요약 · 심마록 Runtime 구현 및 연구 로그 정의' 715 793 17 '#B5C6DB'
$records = @(
    @{Title='inner_turn'; Detail="응답 시간 · 첫 토큰 시간`n파싱 결과 · 표시 대사 · 의도와 강도"},
    @{Title='감정 이벤트'; Detail="전투 진입 · 저체력 · 강제 개입`n요청 수락 · 조작권 반환 관련 이벤트"},
    @{Title='ai_session'; Detail="전투 성향 · 조작 시간 · 이동 거리`n공격·돌진·후퇴 · 명중 · 피해 · 체력"},
    @{Title='슬롯 저장'; Detail="Memory/에 검색용 기억을 보존`nplayer_save.json에 감정·퀘스트 상태 저장"}
)
$y=259
foreach($entry in $records){
    Label $entry.Title 1106 $y 22 '#81BAFF'
    Label $entry.Detail 1106 ($y+34) 19 '#E0E9F5'
    $y+=110
}
Label '로그 파일  research_log_v3.csv' 1106 721 17 '#B5C6DB'
$bitmap.Save((Join-Path $PSScriptRoot 'ax-class-runtime.png'),[Drawing.Imaging.ImageFormat]::Png)
$g.Dispose()
$bitmap.Dispose()
