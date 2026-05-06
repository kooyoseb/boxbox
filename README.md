# boxbox 배포 안내

## 배포 파일

단일 실행 파일:

```text
dist\win-x64\boxbox.exe
```

이 파일 하나로 실행할 수 있는 self-contained Windows x64 배포본입니다.

## 빌드 방법

루트 폴더에서 다음 배치파일을 실행합니다.

```bat
build-single-exe.bat
```

빌드가 끝나면 `dist\win-x64\boxbox.exe`가 생성됩니다.

## 실행 모드

boxbox는 기본적으로 포터블 모드로 동작합니다.

앱 안에서 `실행 모드 관리` 메뉴를 열면 인스톨래이션 모드로 전환할 수 있습니다.

인스톨래이션 모드에서 선택 가능한 작업:

- 지정 경로로 프로그램 파일 복사
- 바탕화면 바로가기 생성
- 시작 메뉴 등록
- 탐색기 우클릭 메뉴 등록
- 압축파일 확장자 연결
- Windows 프로그램 목록 등록

포터블 모드로 다시 전환하면 등록 정보 제거와 설치 폴더 삭제 예약을 수행합니다.

## 주요 기능

- ZIP 압축 생성/열기/풀기
- 7-Zip 또는 unar 같은 외부 코덱 등록
- 7z, rar, alz, egg 등 다양한 압축 형식 처리
- ZIP/ZIPX, 7Z, RAR, TAR, GZ/BZ2/XZ/ZST/LZ/LZMA/LZ4/BROTLI 계열 인식
- CAB/MSI/MSU/WIM/ESD, ISO/IMG/VHD/VMDK/DMG 디스크 이미지 인식
- ARJ/LZH/ACE/ARC/PAK/PEA/ZOO, RPM/DEB/CPIO/SquashFS 인식
- APK/AAB/XAPK/JAR/WAR/VSIX/CRX/XPI 패키지 인식
- 분할 압축/분할 볼륨 확장자 인식
- 압축/풀기 진행 창 표시
- 암호 압축 지원
- boxbox 전용 2중 잠금 파일 지원
- 탐색기 우클릭 메뉴 지원
- 30개 언어 UI 지원

## 언어 지원

설정 메뉴에서 언어를 변경할 수 있습니다.

지원 언어:

```text
ko-KR, en-US, ja-JP, zh-CN, zh-TW, es-ES, fr-FR, de-DE, it-IT, pt-BR,
ru-RU, ar-SA, hi-IN, bn-BD, id-ID, vi-VN, th-TH, tr-TR, pl-PL, nl-NL,
sv-SE, fi-FI, da-DK, nb-NO, cs-CZ, el-GR, he-IL, uk-UA, ro-RO, ms-MY
```

## 코덱

ZIP은 내장 기능으로 처리합니다.

그 외 대부분의 형식은 앱의 `코덱 관리`에서 외부 엔진을 등록하면 처리 범위가 넓어집니다.

권장 코덱:

- 7-Zip: `7z.exe`, `7zz.exe`, `7za.exe`
- unar: `unar.exe`

## 탐색기 메뉴

인스톨래이션 모드에서 탐색기 우클릭 메뉴 등록을 선택하면 다음 메뉴가 추가됩니다.

- boxbox 열기
- boxbox 압축 풀기
- boxbox 압축 설정
- ZIP으로 바로 압축
- 7Z로 바로 압축
- 각각 ZIP으로 압축

파일/폴더 단일 선택과 다중 선택 메뉴를 지원합니다.

## 배포 전 확인

배포 전 다음을 확인하세요.

```bat
dotnet build .\boxbox\boxbox.csproj
build-single-exe.bat
```

확인 항목:

- `dist\win-x64\boxbox.exe` 생성 여부
- 실행파일 아이콘 표시 여부
- 앱 실행 여부
- 언어 설정 변경 여부
- 포터블/인스톨래이션 모드 전환 여부
- 탐색기 메뉴 등록/제거 여부
