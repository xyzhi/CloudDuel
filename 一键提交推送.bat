@echo off
setlocal EnableExtensions DisableDelayedExpansion
chcp 65001 >nul
set "RESULT=1"
title CloudDuel - Git Commit and Push

rem Always operate on the directory containing this script.
cd /d "%~dp0" || exit /b 1
set "COMMIT_MSG_FILE=%TEMP%\cloudduel_commit_%RANDOM%_%RANDOM%.txt"

echo =============================================
echo   CloudDuel - One-click Git Sync
echo =============================================
echo.

where git >nul 2>&1
if errorlevel 1 (
    echo [ERROR] Git not found. Install Git for Windows first.
    goto :failed
)

if not exist ".git" goto :failed
git symbolic-ref --quiet HEAD >nul
if errorlevel 1 (
    echo [ERROR] Check the repository and current branch.
    goto :failed
)

echo [1/4] Checking changes...
git -c core.quotePath=false status --short
if errorlevel 1 goto :failed

echo.
echo [2/4] Staging files...
git add -A
if errorlevel 1 goto :failed

rem If there are no new changes, still push any existing local commits.
git diff --cached --quiet
if errorlevel 2 goto :failed
if not errorlevel 1 (
    echo [INFO] No new changes to commit. Checking remote sync instead.
    goto :push
)

echo.
echo [3/4] Generating commit log and committing...
>"%COMMIT_MSG_FILE%" echo chore: auto sync %DATE% %TIME:~0,8%
>>"%COMMIT_MSG_FILE%" echo.
>>"%COMMIT_MSG_FILE%" echo Changed files:
git diff --cached --name-status >>"%COMMIT_MSG_FILE%"
if errorlevel 1 goto :failed

rem Use the user's Git identity when available. The fallback is local to
rem this one commit and never modifies global Git configuration.
git var GIT_AUTHOR_IDENT >nul 2>&1
if errorlevel 1 (
    echo [INFO] Git identity not configured. Using a temporary auto-commit identity.
    git -c user.name="CloudDuel Auto" -c user.email="auto@localhost" commit -F "%COMMIT_MSG_FILE%"
) else (
    git commit -F "%COMMIT_MSG_FILE%"
)
if errorlevel 1 (
    echo [ERROR] Commit failed. Review the Git output above.
    goto :failed
)

:push
echo.
echo [4/4] Pushing the current branch to origin...
git push -u origin HEAD
if errorlevel 1 (
    echo [ERROR] Push failed. Your local commits are safe.
    echo [HINT] Fix the network or GitHub login, then run this file again.
    goto :failed
)

echo.
echo =============================================
echo [SUCCESS] Commit and push finished.
git log -1 --format="%%h %%s"
echo =============================================
set "RESULT=0"
goto :finish

:failed
set "RESULT=1"
echo.
echo =============================================
echo [FAILED] See the messages above.
echo No local commits have been discarded.
echo =============================================

:finish
if exist "%COMMIT_MSG_FILE%" del /q "%COMMIT_MSG_FILE%" >nul 2>&1
echo.
echo Press any key to close this window...
pause >nul
endlocal & exit /b %RESULT%
