# 我以双手御万剑 · CloudDuel

[玩法设计与手势规则](玩法设计与手势规则.md) 汇总现有试玩、技能列表和肉鸽设计。当前可玩内容为万剑诀与太极回天两段斗法。

Unity 2022.3.62f3c1 的 Windows x64 体感试玩工程。使用笔记本自带摄像头或 USB 摄像头，MediaPipe 在本机运行。双手分别缓冲 100 毫秒，屏幕用半透明手掌显示实际的手指姿势。游戏不保存或上传摄像头画面。

## 直接试玩

Windows 版启动时会使用桌面分辨率无边框全屏，按 Esc 退出。本机直接运行 [CloudDuel.exe](Release/CloudDuel-Win64/CloudDuel.exe)。要分享新版，请先手动运行 [一键打包.bat](Release/一键打包.bat)，再将生成的 ZIP 发给朋友，完整解压后运行同名程序。无需启动 Unity、Python 或命令行。详细手势、镜像校正和重试方法见 [怎么玩.txt](怎么玩.txt)。

| 阶段 | 操作 | 判定 |
| --- | --- | --- |
| 剑修 | 右掌从 1 顺时针扫到 16 | 碰第一球开始 15 秒计时。每球消散后生成一剑。超时重新聚剑 |
| 放剑 | 看到手掌和「推」字同步呼吸时，任意一掌向镜头推 | 保留剑修身后视角 1 秒。可提前把左掌移到左下方、右掌移到右上方 |
| 宗主 | 左红右蓝，各顺序碰 6 球 | 飞剑到半途切到宗主身后，开始 3 秒计时。超时从半途重放来剑，保留剑修进度 |
| 截剑 | 双手画完太极立即展开护盾，手掌继续跟随 | 飞剑撞盾停住后，等掌边再次出现「推」再推掌。提前推不会触发弹反 |
| 弹反 | 左右任一只张开的手向镜头前推 | 成功后右掌停在金环内约一秒或按 R 再战 |

## 免校准的碰球范围

游戏每秒最多检测 5 次人脸，结合脸框宽度和双眼间距估算远近。两手共用实时平滑的半径倍率，施法中也会更新。接近镜头时最小为原半径的 50%，后退到约 1.5 米及以上时最大为 100%。球的外观和推掌判定不受影响。短暂遮脸时保留上次估计，超过 1.2 秒未检测到脸则逐渐恢复默认半径。

场景里 `PalmCamera` 的 `faceReference` 和 `eyeReference` 分别表示参考站位时脸框和眼距占画面宽度的比例，默认是 9% 和 3.6%。这两个值用于估算，视角和脸型都会造成偏差。关闭视频小窗后，手部和人脸检测仍在本机运行。

## 录屏展示

右下角默认显示真人小窗，与手势识别共用同一帧画面。用录屏软件直接录制游戏窗口即可，无需再添加摄像头来源。按 V 隐藏或恢复小窗，手势识别照常运行。按 C 切换摄像头，按 M 同步校正画面和手掌方向。

在 [施法指引](Assets/Duel/Prefabs/施法指引.prefab) 的「真人画面」节点上可调整小窗的最大尺寸和边距。小窗会保留摄像头画幅，在较窄的屏幕上自动缩小以避开光球。

## 编辑器

用 Unity Hub 打开本目录，进入 [CloudDuel.unity](Assets/Duel/CloudDuel.unity)，点击 Play。本工程独立运行。场景只包含双人斗法与云海山峰，角色、武器、特效和环境音效取自 MoneyCultivation 开场并已放入本工程，不包含主城。

在场景内调整 `DuelFlow` 的时间、触碰半径和前推灵敏度，`PalmCamera.reach` 控制手掌移动范围。调小 `pushGrowth` 可降低前推所需的掌面变化。普通摄像头通过短时间内掌宽、掌长同步增大来估计前推，无法直接测得厘米距离。

- [施法指引](Assets/Duel/Prefabs/施法指引.prefab) 保存界面、两个起手点、全部球位、手掌和 TMP 文字。路径使用子物体位置。剑阵按固定 16 剑制作，可直接调整球位。
- [演武峰与云海](Assets/Duel/Prefabs/演武峰%20·%20云海.prefab) 保存山峰、云层和白鹤。角色、镜头锚点及镜头参数在场景里。放剑后固定使用「宗主机位」，可在场景中调整该物体的位置与俯角。
- [DuelStage.cs](Assets/Duel/DuelStage.cs) 控制飞剑、动作、镜头和特效。[PalmTrack.cs](Assets/Duel/PalmTrack.cs) 处理手掌和前推，[DuelFlow.cs](Assets/Duel/DuelFlow.cs) 控制施法及重试。

## 重新发布

关闭本工程及试玩程序，双击 Release 目录的 [一键打包.bat](Release/一键打包.bat)。它会重建 Release/CloudDuel-Win64/CloudDuel.exe 与数据目录，并同时更新 ZIP，结束后按任意键退出。失败时查看 Logs/Build-Win64.log。也可以在 Windows 编辑器选择 `Cloud Duel / Build Windows x64 ZIP`。使用 Unity 的 Windows Mono 构建支持和 Visual Studio 2022 的 x64 Visual C++ 运行库。若构建机使用非默认路径，可将环境变量 `CLOUD_DUEL_CRT` 指向 `Microsoft.VC143.CRT` 文件夹。玩家不需要这些开发工具。

选择 Cloud Duel / Build Windows x64 EXE 可以只更新 Release/CloudDuel-Win64 里的试玩程序，保留已有 ZIP。正式包只需分享 Release/CloudDuel-Win64.zip。请勿在播放器目录内存放个人文件。

本地 UPM 包是 MediaPipe Unity Plugin 0.16.3 的 Windows x64 运行时子集。保留原始运行时代码、原生库和第三方声明。手部模型 `hand_landmarker.task` 和插件附带的 BlazeFace 短距模型 `blaze_face_short_range.tflite` 随 `Assets/StreamingAssets` 发布。

## 回归测试

可选的 `DUEL_FACE_SAMPLE` 指向插件测试目录中的 lenna.png，验证原生人脸检测和近距离缩放。测试图不随正式版发布。

批处理执行 `CloudDuelBuild.Validation` 可在 `test/Verification/` 生成带 `CLOUD_DUEL_REPLAY` 的验证版。将 `DUEL_CAPTURE` 指向已有的测试输出目录，启动该验证版即可自动回放两局并输出离屏截图。可选的 `DUEL_HAND_SAMPLE` 与 `DUEL_THUMB_SAMPLE` 分别接受 MediaPipe 的 woman_hands.jpg 和插件测试图 thumb-up.jpg。验证日志以 `REPLAY PASS` 表示通过。正式版不编入模拟输入、测试图检测入口或截图代码。
