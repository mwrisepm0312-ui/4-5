@echo off
chcp 65001 >nul
rem ─────────────────────────────────────────────
rem  피스메이커 전시 종료 (PC·휴대폰 프로그램과 안내판을 모두 끔)
rem ─────────────────────────────────────────────
cd /d "%~dp0"
title 피스메이커 전시 종료
echo 전시를 끝내는 중이에요...

rem 안내판에게 끝내라고 알림 → 안내판이 게임 프로그램을 끄고 스스로 닫힘
if not exist "system" mkdir "system"
type nul > "system\stop.flag"
timeout /t 3 /nobreak >nul

rem 남아 있으면 강제로 끔
if exist "system\board.pid" for /f %%p in (system\board.pid) do taskkill /pid %%p /f >nul 2>&1
del "system\board.pid" >nul 2>&1
del "system\stop.flag" >nul 2>&1
taskkill /im PeaceMaker_PC.exe /f >nul 2>&1
taskkill /im PeaceMaker_Phone.exe /f >nul 2>&1
echo 끝났어요.
timeout /t 2 /nobreak >nul
