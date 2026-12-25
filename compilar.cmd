@echo off
cd /d "%~dp0"
set FW=%windir%\Microsoft.NET\Framework64\v4.0.30319
rem dados\versao.txt: numero da versao e commit/data desta compilacao (aparece na HUD e no celular)
rem O numero e a quantidade de commits mais 75, para seguir a numeracao das versoes (1.77 no 2o commit).
set N=
for /f %%i in ('git rev-list --count HEAD 2^>nul') do set /a N=%%i+75
if not exist dados mkdir dados
type nul > dados\versao.txt
if defined N >dados\versao.txt echo %N%
git log -1 --format="%%h|%%cd" --date=format:"%%d/%%m/%%Y %%H:%%M" >> dados\versao.txt 2>nul
if exist versao.txt del versao.txt
"%FW%\csc.exe" /nologo /target:winexe /win32icon:imagens\futebol.ico /out:"eFootball Bot.exe" /r:bibliotecas\Nefarius.ViGEm.Client.dll /r:"%FW%\netstandard.dll" /r:"%FW%\WPF\UIAutomationClient.dll" /r:"%FW%\WPF\UIAutomationTypes.dll" /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\System.Runtime.dll" /r:"%FW%\System.Runtime.WindowsRuntime.dll" /r:"%windir%\System32\WinMetadata\Windows.Foundation.winmd" /r:"%windir%\System32\WinMetadata\Windows.Graphics.winmd" /r:"%windir%\System32\WinMetadata\Windows.Media.winmd" /r:"%windir%\System32\WinMetadata\Windows.Globalization.winmd" /r:"%windir%\System32\WinMetadata\Windows.Storage.winmd" codigo\*.cs
if errorlevel 1 exit /b 1
rem Confere se o bot ainda reconhece as telas da pasta testes (so avisa, nao impede de abrir). Detalhes em logs\teste.txt.
start "" /wait "eFootball Bot.exe" test
if errorlevel 1 (echo AVISO: o teste das telas falhou. Veja logs\teste.txt.) else echo Teste das telas: tudo certo.
exit /b 0
