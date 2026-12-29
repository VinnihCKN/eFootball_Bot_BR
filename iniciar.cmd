@echo off
setlocal
rem Baixa a versao nova do GitHub, recompila se mudou e abre o bot.
rem ---------
cd /d "%~dp0"
rem Chamado pelo botao Atualizar da HUD: espera o bot terminar de fechar (ate 20 s).
if /i "%~1"=="aguardar" (
  for /l %%n in (1,1,20) do (
    tasklist /fi "imagename eq Efootball Bot BR.exe" | find /i "Efootball Bot BR.exe" >nul && timeout /t 1 /nobreak >nul
  )
)
tasklist /fi "imagename eq Efootball Bot BR.exe" | find /i "Efootball Bot BR.exe" >nul && (
  echo O bot ja esta aberto. Feche ele para atualizar.
  timeout /t 5 >nul
  exit /b 1
)
set ANTES=
for /f %%i in ('git rev-parse HEAD 2^>nul') do set ANTES=%%i
echo Procurando atualizacao...
set "EFOOTBALL_CHECKED=ok"
set "U=https://github.com/VinnihCKN/eFootball_Bot_BR.git"
set "R=refs/atualizacao/main"
if /i not "%~2"=="recebido" git fetch -q %U% +refs/heads/main:%R% || set "EFOOTBALL_CHECKED=offline"
if "%EFOOTBALL_CHECKED%"=="ok" git merge --ff-only %R%
if errorlevel 1 set "EFOOTBALL_CHECKED=pending"
if "%EFOOTBALL_CHECKED%"=="offline" echo Sem acesso ao GitHub. Confira a internet.
if not "%EFOOTBALL_CHECKED%"=="ok" echo Nao foi possivel atualizar agora. Abrindo a versao que ja esta aqui.
rem Nao mude a posicao da linha "if errorlevel 1" acima: o cmd le este arquivo por posicao, e a atualizacao troca o arquivo no meio.
set DEPOIS=
for /f %%i in ('git rev-parse HEAD 2^>nul') do set DEPOIS=%%i
if not exist "Efootball Bot BR.exe" set ANTES=nova
rem Recompila tambem se o executavel foi compilado de outro commit (dados\versao.txt, 2a linha antes do "|").
set COMPILADO=
if exist dados\versao.txt for /f "usebackq skip=1 tokens=1 delims=|" %%i in ("dados\versao.txt") do set COMPILADO=%%i
set ATUAL=
for /f %%i in ('git log -1 --format^=%%h 2^>nul') do set ATUAL=%%i
if not "%COMPILADO%"=="%ATUAL%" set ANTES=nova
if not "%ANTES%"=="%DEPOIS%" (
  echo Compilando a versao nova...
  call "%~dp0compilar.cmd"
  if errorlevel 1 (
    echo A compilacao falhou. Veja as mensagens acima.
    if /i not "%~2"=="recebido" pause
    exit /b 1
  )
)
start "" "Efootball Bot BR.exe"
