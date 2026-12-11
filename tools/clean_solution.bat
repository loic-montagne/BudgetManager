@echo off
setlocal EnableExtensions DisableDelayedExpansion

rem ============================================================================
rem Nettoie les sorties de compilation, de tests et de mutation.
rem
rem Emplacement attendu :
rem   <racine-du-depot>\tools\clean_solution.bat
rem ============================================================================

set "SCRIPT_DIR=%~dp0"
for %%I in ("%SCRIPT_DIR%..") do set "ROOT_DIR=%%~fI"

echo.
echo === Nettoyage de la solution ===
echo Racine : "%ROOT_DIR%"
echo.

if not exist "%ROOT_DIR%\BudgetManager.sln" (
    echo [ERREUR] BudgetManager.sln introuvable. Nettoyage annule.
    exit /b 1
)

rem Ne pas entrer dans les dependances npm ni suivre les jonctions.
powershell.exe -NoProfile -Command ^
    "$ErrorActionPreference = 'Stop';" ^
    "$root = Get-Item -LiteralPath $env:ROOT_DIR;" ^
    "$targets = @('bin', 'obj', 'packages', '.vs', 'TestResults', 'tests_results');" ^
    "$deleted = 0; $failed = 0;" ^
    "$pending = [Collections.Generic.Stack[IO.DirectoryInfo]]::new();" ^
    "$pending.Push($root);" ^
    "while ($pending.Count) {" ^
    "    $parent = $pending.Pop();" ^
    "    foreach ($dir in (Get-ChildItem -LiteralPath $parent.FullName -Directory -Force)) {" ^
    "        if ($dir.Name -in @('.git', 'node_modules') -or ($dir.Attributes -band [IO.FileAttributes]::ReparsePoint)) { continue };" ^
    "        if ($dir.Name -in $targets -or ($dir.Name -eq 'mutation_results' -and $parent.FullName -eq $root.FullName)) {" ^
    "            try {" ^
    "                Write-Host ('  Suppression : ' + $dir.FullName);" ^
    "                Remove-Item -LiteralPath $dir.FullName -Recurse -Force;" ^
    "                $deleted++;" ^
    "            } catch { Write-Warning $_.Exception.Message; $failed++ };" ^
    "        } else { $pending.Push($dir) };" ^
    "    };" ^
    "};" ^
    "Write-Host ('Nombre de dossiers supprimes : ' + $deleted);" ^
    "if ($failed) { exit 1 }"
exit /b %ERRORLEVEL%
