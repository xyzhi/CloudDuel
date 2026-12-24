@echo off
setlocal EnableExtensions DisableDelayedExpansion
chcp 65001 >nul
title CloudDuel - Git Pull
set "RESULT=1"
cd /d "%~dp0" || goto :failed
set "COMMIT_MSG_FILE=%TEMP%\cloudduel_pull_commit_%RANDOM%_%RANDOM%.txt"

echo =============================================
echo   CloudDuel - 一键拉取
echo =============================================
echo.
where.exe git.exe >nul 2>&1
if errorlevel 1 (
    echo [错误] 未找到 Git，请先安装 Git for Windows。
    goto :finish
)
if not exist ".git" (
    echo [错误] 请将此脚本放在 Git 项目根目录。
    goto :finish
)
set "BRANCH="
for /f "delims=" %%B in ('git symbolic-ref --quiet --short HEAD') do set "BRANCH=%%B"
if not defined BRANCH (
    echo [停止] 当前没有检出分支。请先切换到需要更新的本地分支。
    goto :finish
)
git rev-parse --verify HEAD >nul 2>&1
if errorlevel 1 goto :failed

echo [1/4] 检查本地文件和暂存区...
git diff --quiet --diff-filter=U --
if errorlevel 2 goto :failed
if errorlevel 1 (
    echo [停止] 以下文件仍有未解决的冲突：
    git -c core.quotePath=false diff --name-only --diff-filter=U --
    echo 请先解决以上冲突，再继续拉取。
    goto :finish
)
for %%S in (MERGE_HEAD CHERRY_PICK_HEAD REVERT_HEAD rebase-apply rebase-merge sequencer) do (
    for /f "delims=" %%P in ('git rev-parse --git-path %%S') do if exist "%%P" (
        echo [停止] 有未完成的 Git 操作，请先处理。
        goto :finish
    )
)
rem 拉取前先提交全部本地修改（包括新建文件），不再因工作区不干净而停止。
git add -A
if errorlevel 1 (
    echo [失败] 暂存本地修改失败，未拉取，请查看上方 Git 提示。
    goto :finish
)
git diff --cached --quiet
if errorlevel 2 goto :failed
if not errorlevel 1 goto :local_ready

echo [提交] 检测到未提交的修改，先自动提交到本地，再拉取远端。
git -c core.quotePath=false status --short
>"%COMMIT_MSG_FILE%" echo chore: auto sync before pull %DATE% %TIME:~0,8%
>>"%COMMIT_MSG_FILE%" echo.
>>"%COMMIT_MSG_FILE%" echo Changed files:
git diff --cached --name-status >>"%COMMIT_MSG_FILE%"
if errorlevel 1 (
    echo [失败] 生成提交说明失败，未拉取。
    goto :finish
)
git var GIT_AUTHOR_IDENT >nul 2>&1
if errorlevel 1 (
    echo [提示] 未配置 Git 身份，本次提交使用临时自动提交身份。
    git -c user.name="CloudDuel Auto" -c user.email="auto@localhost" commit -F "%COMMIT_MSG_FILE%"
) else (
    git commit -F "%COMMIT_MSG_FILE%"
)
if errorlevel 1 (
    echo [失败] 本地自动提交失败，未拉取；请先解决上方 Git 提示。
    goto :finish
)
echo [完成] 本地修改已提交。

:local_ready
echo.
echo [2/4] 获取远端分支 "origin/%BRANCH%" ...
git fetch --no-tags --no-recurse-submodules origin "refs/heads/%BRANCH%"
if errorlevel 1 (
    echo [失败] 获取远端分支失败，请查看上方 Git 提示。
    goto :finish
)

echo [3/4] 检查提交历史...
git merge-base --is-ancestor FETCH_HEAD HEAD
if errorlevel 2 goto :failed
if not errorlevel 1 (
    echo [完成] 本地已包含远端的全部提交，无需拉取。
    goto :success
)
git merge-base --is-ancestor HEAD FETCH_HEAD
if errorlevel 2 goto :failed
if errorlevel 1 goto :rebase
echo [4/4] 快进到远端最新提交...
git merge --ff-only --no-autostash --no-overwrite-ignore FETCH_HEAD
if errorlevel 1 goto :failed
echo [完成] 已快进到远端最新提交。
goto :success

:rebase
echo [4/4] 本地和远端各有新提交，正在将本地提交变基到远端最新提交...
git rebase FETCH_HEAD
if errorlevel 1 goto :rebase_stopped
echo [完成] 本地提交已重放到远端最新提交之后。
goto :success

:rebase_stopped
echo.
echo [停止] 自动变基未完成，本地提交仍然保留。
echo 冲突或失败原因见上方 Git 提示；冲突文件如下：
git -c core.quotePath=false diff --name-only --diff-filter=U --
echo.
echo 如需手动解决：编辑冲突文件后执行 git add ^<文件^> 与 git rebase --continue。
echo 如需取消本次变基：执行 git rebase --abort，回到自动提交完成后的状态。
echo 按上方提示完成或中止变基后，再运行本脚本即可继续拉取。
goto :finish

:success
git log -1 --oneline
set "RESULT=0"
goto :finish

:failed
echo [失败] 拉取未完成，请查看上方 Git 提示。

:finish
if exist "%COMMIT_MSG_FILE%" del /q "%COMMIT_MSG_FILE%" >nul 2>&1
echo.
echo 按任意键关闭窗口...
pause >nul
endlocal & exit /b %RESULT%
