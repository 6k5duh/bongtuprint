# 경조사 봉투 인쇄 개발 인수인계

2026-12-09 기준으로 프로그램은 실행 시 후면이 기본이다. 미리보기 오른쪽 위에서 전면을 선택해 경조사 문구나 직접 입력한 글을 인쇄할 수 있다. 다음 실기 확인은 HP LaserJet P1566에서 두 규격의 앞뒤 인쇄 방향과 글자 위치를 대조하는 것이다.

## 인쇄 동작과 치수

| 항목 | 회사 봉투 | 조합 봉투 |
| --- | ---: | ---: |
| 가로 | 100.3 mm | 100.5 mm |
| 덮개 끝에서 바닥까지 펼친 전체 길이 | 240 mm | 239 mm |

- **글자 배치** — 뒷면 왼쪽 아래에 이름을 세로로 쓰고 오른쪽에 부서를 둔다. 부서는 생략할 수 있다. 기본 배치에서 이름 열의 중심은 왼쪽에서 16 mm, 마지막 글자 칸의 하단은 바닥에서 19 mm다. 부서 열은 4 mm 위에서 끝난다.
- **전면** — `Inscription.Front`는 미리보기의 덮개 깊이(21 mm)를 제외한 몸통의 중심에 40pt 한 줄을 세로로 배치한다. 글자 칸은 16 mm이며 글자 사이에 빈 칸 하나를 두어 중심 간격은 32 mm다. 급지와 위치 보정은 후면과 같은 프린터·봉투 설정을 사용한다. 직접 입력은 두 규격 모두 공백을 포함해 한 줄 최대 7글자다. 공백뿐이거나 한 줄을 넘는 문구는 인쇄 버튼을 비활성화한다.
- **후면 글꼴** — 이름과 부서 모두 25pt다. Windows에서는 궁서체를 먼저 찾고, 없으면 궁서·바탕·맑은 고딕 순으로 시도한다. 글자 칸의 세로 간격은 10 mm, 열 중심 간격은 12.5 mm다. 긴 부서명은 오른쪽 열부터 읽는 세로 두 줄로 배치한다.
- **용지와 급지** — Windows 드라이버가 A4로 설정돼 있어도 바로 한 장을 전송한다. 글자의 크기와 위치는 펼친 봉투 기준 mm로 계산한다. 드라이버의 용지 폭은 왼쪽·가운데·오른쪽 급지 위치의 원점을 구할 때 사용한다. 기본은 가운데 급지다.
- **프린터별 보정** — 마지막으로 고른 프린터를 우선 사용한다. 첫 실행에서는 설치 목록의 P1566 또는 P1560 시리즈를 우선 선택한다. 프린터와 봉투 조합마다 상하·좌우 이동량, 180° 회전, 급지 위치를 저장한다. 저장 경로는 `%LOCALAPPDATA%\BongtuPrint\settings.xml`이며 부서와 이름은 저장하지 않는다.

## 변경할 파일 찾기

| 작업 | 파일과 진입점 |
| --- | --- |
| 봉투 치수·글꼴·세로쓰기 변경 | [src/Envelope.cs](src/Envelope.cs)의 `Envelope`, `Inscription`. 미리보기와 인쇄가 같은 `Draw`를 사용한다. |
| 미리보기의 덮개·치수선·봉투 윤곽 변경 | [src/Preview.cs](src/Preview.cs). 덮개 모양은 예시이며 실제 인쇄에는 글자만 들어간다. |
| 경조사 선택 항목과 인쇄 문구 변경 | [src/Occasion.cs](src/Occasion.cs)의 `Options`. 마지막 원소는 `Custom`이다. 참고 자료는 [README의 전면 문구](README.md#전면-문구)에 있다. |
| 입력창·프린터 선택·인쇄 버튼 변경 | [src/App.cs](src/App.cs)의 `MainWindow`, `ReloadPrinters`, `Submit` |
| 보정 화면·설정 저장 변경 | [src/Calibration.cs](src/Calibration.cs), [src/Preferences.cs](src/Preferences.cs) |
| 드라이버 호출·급지 원점·대기열 전송 변경 | [src/WindowsPrint.cs](src/WindowsPrint.cs)의 `Print`, `Spool` |
| 실행 파일과 창의 아이콘 변경 | [assets/BongtuPrint.ico](assets/BongtuPrint.ico), [build.cmd](build.cmd) |

## Windows에서 빌드하고 테스트하기

Windows 10 또는 11과 .NET Framework 4.5 이상을 사용한다. 저장소 루트에서 **명령 프롬프트(cmd.exe)** 를 열고 다음 명령을 실행한다. 빌드 결과는 `dist\BongtuPrint.exe`다.

```bat
build.cmd
```

같은 창에서 아래 명령으로 레이아웃 테스트를 실행한다. 테스트는 프린터 없이 두 규격의 한글 렌더링, 회전, 긴 부서명 줄바꿈, A4 급지 위치 계산과 설정 저장·복원을 검사한다. [tests/LayoutChecks.cs](tests/LayoutChecks.cs)

```bat
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /target:exe /codepage:65001 /out:dist\LayoutChecks.exe /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Xml.dll src\Envelope.cs src\Preferences.cs tests\LayoutChecks.cs && dist\LayoutChecks.exe
```

Linux 클라우드에서도 Mono, libgdiplus, 한글 글꼴(예: Noto Serif CJK KR)이 설치돼 있으면 같은 소스로 레이아웃을 검사할 수 있다.

```sh
mcs -r:System.Core -r:System.Drawing -r:System.Xml -out:/tmp/BongtuLayoutChecks.exe src/Envelope.cs src/Preferences.cs tests/LayoutChecks.cs &&
  mono /tmp/BongtuLayoutChecks.exe
```

## 검증 기록과 다음 실기 확인

기준 배포본은 클라우드에서 빌드했고 레이아웃 테스트를 통과했다. 별도의 A4 모의 드라이버에서도 두 규격과 두 방향으로 후면, 전면, 위치를 보정한 전면을 인쇄한 12개 작업이 한 장씩 완료됐다. 후면의 기존 글자 배치와 전면의 중앙 좌표 및 보정 이동량을 대조했다. 이 모의 드라이버는 당시 클라우드 작업에서 사용한 도구이며 저장소에는 레이아웃 테스트가 들어 있다.

**실제 P1566에서의 급지와 인쇄 위치는 미확인 상태다.** Windows 용지를 A4로 둔 채 덮개를 펼친 봉투에 예시 이름과 부서를 출력한다. 출력이 거꾸로면 **인쇄 위치·방향 보정**에서 180° 회전을 선택한다. 좌우로 크게 벗어나면 급지 위치를 실제 가이드에 맞춘 뒤 mm 단위로 미세 보정한다. 후속 작업자가 재현할 수 있도록 봉투 종류, 드라이버 이름, 먼저 넣은 끝단, 급지 위치와 보정값을 함께 기록한다.

## 프로그램 변경 후 배포

1. 빌드와 테스트를 실행하고, 새 실행 파일로 미리보기를 확인한다.
2. [사용 안내](README.md)를 기준으로 배포용 `사용방법.txt`를 준비한다. `downloads/BongtuPrint-Windows.zip`의 최상위에 새 `BongtuPrint.exe`와 `사용방법.txt`를 넣는다.
3. ZIP을 다시 열어 실행 파일이 방금 빌드한 파일과 같은지 확인한다. 소스와 ZIP을 함께 반영하면 기존 다운로드 링크에서 새 버전을 받을 수 있다. [현재 Windows 배포본](downloads/BongtuPrint-Windows.zip?raw=true)
