@echo off
chcp 65001 >nul
rem ─────────────────────────────────────────────
rem  피스메이커 전시 시작
rem  PC 프로그램 1개 + 휴대폰 프로그램 4개를 띄우고 화면을 나눔 (안내판 포함)
rem  끝낼 때는 '전시 종료.bat'
rem ─────────────────────────────────────────────
cd /d "%~dp0"
title 피스메이커 전시 시작

if not exist "PC\PeaceMaker_PC.exe" goto :nopc
if not exist "Phone\PeaceMaker_Phone.exe" goto :nophone

rem 지난번에 남은 프로그램 정리
if exist "system\board.pid" for /f %%p in (system\board.pid) do taskkill /pid %%p /f >nul 2>&1
del "system\board.pid" >nul 2>&1
del "system\stop.flag" >nul 2>&1
taskkill /im PeaceMaker_PC.exe /f >nul 2>&1
taskkill /im PeaceMaker_Phone.exe /f >nul 2>&1
if not exist "logs" mkdir "logs"

echo 피스메이커 전시를 시작해요. 잠시만 기다려 주세요...
start "" powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "%~dp0system\PeaceMakerBoard.ps1"

rem 안내판이 켜졌는지 확인 (PowerShell이 막힌 PC 대비)
timeout /t 8 /nobreak >nul
if exist "system\board.pid" exit /b
echo.
echo [!] 안내판이 켜지지 않았어요.
echo     이 PC에서 PowerShell 실행이 막혀 있을 수 있어요. 사용 안내.txt 의 '문제 해결'을 봐 주세요.
echo     기록: logs\launcher.txt
pause
exit /b

:nopc
echo [!] PC\PeaceMaker_PC.exe 가 없어요.
echo     PC 프로젝트에서 'PeaceMaker → 전시용 빌드 (Windows)' 메뉴를 실행해 주세요.
pause
exit /b

:nophone
echo [!] Phone\PeaceMaker_Phone.exe 가 없어요.
echo     모바일 프로젝트에서 'PeaceMaker → 전시용 빌드 (Windows)' 메뉴를 실행해 주세요.
pause
exit /b
