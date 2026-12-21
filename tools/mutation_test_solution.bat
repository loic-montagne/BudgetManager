@echo off
setlocal EnableExtensions
set "DOTNET_CLI_UI_LANGUAGE=en-US"
set "VSLANG=1033"
set "LAYER=Domain"
set "REPORT_DIR=domain"

if not "%~2"=="" goto :invalid
if /i "%~1"=="--help" goto :help
if /i "%~1"=="--check" goto :restore
if /i "%~1"=="--domain" goto :restore
if /i "%~1"=="--application" (
    set "LAYER=Application"
    set "REPORT_DIR=application"
    goto :restore
)
if /i "%~1"=="--infrastructure" (
    set "LAYER=Infrastructure"
    set "REPORT_DIR=infrastructure"
    goto :restore
)
if /i "%~1"=="--web" (
    set "LAYER=Web"
    set "REPORT_DIR=web"
    goto :restore
)
if not "%~1"=="" goto :invalid

:restore
pushd "%~dp0.." || exit /b 1
dotnet tool restore --tool-manifest dotnet-tools.json
if errorlevel 1 goto :failure
if /i "%~1"=="--check" (
    dotnet tool run dotnet-stryker -- --help >nul
    if errorlevel 1 goto :failure
    echo [OK] Stryker.NET est disponible.
    popd
    exit /b 0
)

if /i "%LAYER%"=="Infrastructure" (
    set "InfrastructureMutationTests=true"
    cd /d "src\BudgetManager.Infrastructure" || goto :failure
) else (
    cd /d "tests\BudgetManager.%LAYER%.Tests" || goto :failure
)
echo [TEST] Mutations du projet BudgetManager.%LAYER%...
dotnet tool run dotnet-stryker -- --output "../../mutation_results/%REPORT_DIR%" --skip-version-check --break-on-initial-test-failure --threshold-high 95 --threshold-low 95 --break-at 95
set "RESULT=%ERRORLEVEL%"
popd
exit /b %RESULT%

:failure
echo [ERREUR] Impossible de preparer les tests de mutation.
popd
exit /b 1

:invalid
echo [ERREUR] Arguments invalides.
call :help
exit /b 2

:help
echo Usage : tools\mutation_test_solution.bat [--domain ^| --application ^| --infrastructure ^| --web ^| --check ^| --help]
echo Sans argument, analyse la couche Domain.
echo --check restaure et verifie Stryker.NET sans lancer les mutations.
echo Chaque analyse echoue si le score de mutation est inferieur a 95 pourcent.
exit /b 0
