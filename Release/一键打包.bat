@echo off
setlocal
chcp 65001 >nul
pushd "%~dp0.." || exit /b 1
set "EDITOR=D:\Program Files\Unity Hub\Editor\2022.3.62f3c1\Editor\Unity.exe"
set "LOG=%CD%\Logs\Build-Win64.log"
set "OUT=%CD%\Release\CloudDuel-Win64"
set "ZIP=%OUT%.zip"
set "RC=1"
if not exist "Logs" mkdir "Logs"
if not exist "%EDITOR%" (
    echo 找不到 Unity 编辑器，请检查路径 "%EDITOR%"
    goto done
)
if not exist "Assets\Duel\CloudDuel.unity" (
    echo 找不到《我以双手御万剑》场景。
    goto done
)
if /i "%~1"=="--check" (
    echo 路径检查完成，未执行构建。
    popd
    exit /b 0
)
echo 第一步  重新生成无边框全屏 EXE 和游戏数据
echo 第二步  保留上述文件，并生成用于分享的 ZIP
echo 请先关闭本工程的 Unity 窗口和正在运行的 CloudDuel.exe。
start "" /wait "%EDITOR%" -batchmode -nographics -quit -projectPath "%CD%" -buildTarget Win64 -executeMethod CloudDuelBuild.Windows -logFile "%LOG%"
if errorlevel 1 goto failed
if not exist "%OUT%\CloudDuel.exe" goto failed
if not exist "%OUT%\CloudDuel_Data\level0" goto failed
findstr /L /C:"Cloud Duel Windows x64 built at" "%LOG%" >nul || goto failed
if not exist "%ZIP%" goto failed
findstr /L /C:"Cloud Duel ZIP saved at" "%LOG%" >nul || goto failed
echo.
echo 打包完成！
echo 试玩程序 "%OUT%\CloudDuel.exe"
echo 分享压缩包 "%ZIP%"
set "RC=0"
goto done

:failed
echo 打包失败，请确认已关闭本工程及游戏，再查看日志 "%LOG%"

:done
echo.
echo 按任意键退出...
pause >nul
popd
exit /b %RC%
