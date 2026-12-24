using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CloudDuel
{
    [System.Serializable]
    public sealed class PromptEcho
    {
        public TextMeshProUGUI layer;
        [Min(.1f)] public float duration = .62f;
        [Range(1, 5)] public float expansion = 3;
        private float started;

        public void Play(string text, float now)
        {
            started = now;
            layer.text = text;
            layer.gameObject.SetActive(true);
        }

        public void Display(float now)
        {
            if (!layer.gameObject.activeSelf) return;
            float t = Mathf.Clamp01((now - started) / duration);
            layer.rectTransform.localScale = Vector3.one * Mathf.Lerp(1, expansion, 1 - (1-t)*(1-t));
            layer.alpha = .64f * (1-t) * (1-t);
            if (t >= 1) layer.gameObject.SetActive(false);
        }
    }

    public sealed class DuelGuide : MonoBehaviour
    {
        [Header("御剑")]
        public GameObject circle;
        public SpiritOrb[] swords;
        public RouteInk swordRoute;
        [Header("太极")]
        public GameObject seal;
        public SpiritOrb[] red, blue;
        public RouteInk redRoute, blueRoute;
        [Header("指引")]
        public string victoryTitle;
        public TMP_Text title, progress, instruction, hint;
        public PromptEcho instructionEcho;
        public TMP_Text leftLabel, rightLabel;
        public RawImage leftStatus, rightStatus;
        public RectTransform replaySpot;
        public Image replayProgress;
        public GameObject caption;
        [Tooltip("迎剑时将提示上移，避开来剑轨迹")]
        public float incomingCaptionLift;
        public SpiritPalm leftPalm, rightPalm;
        [Header("真人画面")]
        public RectTransform videoFrame;
        public RawImage playerVideo;
        [Min(0)] public float videoClearance = 500;

        private DuelFlow game;
        private Vector2 captionHome;
        private Vector2 videoBounds;
        private bool showVideo = true;
        private float lastCanvasWidth;
        private bool loggedVideo;
        private int shownStep = -1;
        private bool showStamp;
        private string lastPrompt;
        private static readonly Color LeftColor = new Color(1, .43f, .32f);
        private static readonly Color RightColor = new Color(.32f, .86f, 1);
        private static readonly Color Off = new Color(.86f, .91f, 1, .52f);

        public void Prepare(DuelFlow owner)
        {
            game = owner;
            captionHome = ((RectTransform)caption.transform).anchoredPosition;
            videoBounds = videoFrame.sizeDelta;
        }

        private void DisplayVideo(Texture source)
        {
            if (Input.GetKeyDown(KeyCode.V)) showVideo = !showVideo;
            bool visible = showVideo && source != null;
            if (videoFrame.gameObject.activeSelf != visible)
                videoFrame.gameObject.SetActive(visible);
            if (!visible)
            {
                if (playerVideo.texture != null) playerVideo.texture = null;
                return;
            }

            float canvasWidth = ((RectTransform)transform).rect.width;
            if (playerVideo.texture == source && Mathf.Approximately(canvasWidth, lastCanvasWidth)) return;
            lastCanvasWidth = canvasWidth;
            playerVideo.texture = source;
            // Keep the entire image, including fingertips near the edges. Reserve
            // the blue arc's rightmost lower target on narrower desktop displays.
            Vector2 border = -playerVideo.rectTransform.sizeDelta;
            float room = canvasWidth * .5f + videoFrame.anchoredPosition.x - videoClearance;
            float width = Mathf.Min(videoBounds.x, Mathf.Max(144, room));
            float scale = Mathf.Min((width - border.x) / source.width,
                (videoBounds.y - border.y) / source.height);
            videoFrame.sizeDelta = new Vector2(source.width, source.height) * scale + border;
            if (!loggedVideo)
            {
                Debug.Log($"Cloud Duel: live inset {source.width}x{source.height}, frame {videoFrame.sizeDelta}.");
                loggedVideo = true;
            }
        }

        public void SetPhase()
        {
            Phase state = game.State;
            shownStep = -1;
            circle.SetActive(state == Phase.Summon);
            seal.SetActive(state == Phase.Incoming);
            replaySpot.gameObject.SetActive(state == Phase.Victory);
            bool approaching = state == Phase.Incoming || state == Phase.Hit;
            ((RectTransform)caption.transform).anchoredPosition =
                captionHome + Vector2.up * (approaching ? incomingCaptionLift : 0);
            caption.SetActive(state != Phase.Launch && state != Phase.Return);
            if (state == Phase.Summon)
            {
                foreach (var orb in swords) orb.ResetOrb();
            }
            if (approaching)
            {
                PreparePath(red, redRoute, state == Phase.Hit);
                PreparePath(blue, blueRoute, state == Phase.Hit);
            }
            title.text = state == Phase.Victory ? victoryTitle : game.MasterView ? "太极回天" : "万剑诀";
            progress.text = game.MasterView ? "宗主" : "剑修";
            showStamp = false;
        }

        private static void PreparePath(SpiritOrb[] orbs, RouteInk route, bool preview)
        {
            route.gameObject.SetActive(!preview);
            for (int i = 0; i < orbs.Length; i++)
            {
                orbs[i].gameObject.SetActive(!preview || i == 0);
                orbs[i].ResetOrb();
            }
        }

        public void Display(float now)
        {
            var state = game.State;
            var input = game.tracker;
            DisplayVideo(input.Preview);
            bool left = input.Left.Visible(now) && input.Started;
            bool right = input.Right.Visible(now) && input.Started;
            bool push = state == Phase.SwordsReady || state == Phase.Counter;
            bool preview = state == Phase.Hit && game.Age > .39f;
            bool show = state == Phase.Summon || state == Phase.SwordsReady || preview
                || (game.MasterView && state != Phase.Hit);
            if (preview)
            {
                if (!seal.activeSelf) seal.SetActive(true);
                red[0].Display(0, 0, now);
                blue[0].Display(0, 0, now);
            }
            leftLabel.color = leftStatus.color = left ? LeftColor : Off;
            rightLabel.color = rightStatus.color = right ? RightColor : Off;
            leftPalm.Display(input.Left, now, input.Started && show, push);
            rightPalm.Display(input.Right, now, input.Started && show, push);
            if (state == Phase.Summon)
            {
                DrawRoute(swords, swordRoute, game.Swords, now);
                int seconds = Mathf.CeilToInt(game.SummonLeft * game.summonSeconds);
                int step = 1000 * game.Swords + seconds;
                if (shownStep != step)
                {
                    shownStep = step;
                    progress.text = game.Swords == 0 ? "剑修    0 / 16" : $"剑修    {game.Swords} / 16     余 {seconds} 秒";
                }
            }
            if (state == Phase.Incoming)
            {
                DrawRoute(red, redRoute, game.Red, now);
                DrawRoute(blue, blueRoute, game.Blue, now);
                int tenths = Mathf.Max(0, Mathf.CeilToInt((game.incomingSeconds - game.Age) * 10));
                int step = (game.Red * 10 + game.Blue) * 1000 + tenths;
                if (shownStep != step)
                {
                    shownStep = step;
                    string time = $"余 {tenths / 10}.{tenths % 10} 秒";
                    if (tenths <= 10 && !game.Formed) time = $"<color=#FF916F>{time}</color>";
                    progress.text = $"宗主    <color=#FFAE93>红 {game.Red} / {red.Length}</color>    <color=#9BE9FF>蓝 {game.Blue} / {blue.Length}</color>    {time}";
                }
                if (game.Formed && !showStamp)
                {
                    seal.SetActive(false);
                    showStamp = true;
                }
            }
            if (state == Phase.Victory)
            {
                progress.text = "切磋告捷";
                replayProgress.fillAmount = game.ReplayProgress;
            }
            UpdateWords(input, state);
            if (caption.activeSelf && input.Started)
            {
                if (lastPrompt != instruction.text)
                {
                    lastPrompt = instruction.text;
                    instructionEcho.Play(lastPrompt, now);
                }
                instructionEcho.Display(now);
            }
            else
            {
                lastPrompt = null;
                instructionEcho.layer.gameObject.SetActive(false);
            }
        }

        private static void DrawRoute(SpiritOrb[] orbs, RouteInk path, int index, float clock)
        {
            path.Advance(index);
            for (int i = 0; i < orbs.Length; i++) orbs[i].Display(i, index, clock);
        }

        private void Words(string first, string second)
        {
            if (instruction.text != first) instruction.text = first;
            if (hint.text != second) hint.text = second;
        }

        private void UpdateWords(PalmCamera input, Phase state)
        {
            if (!input.Started)
            {
                if (!caption.activeSelf) caption.SetActive(true);
                if (input.Failed)
                    Words("摄像头暂不可用", "检查相机权限与占用，按 C 重连");
                else Words("正在连接摄像头", "镜头连通后继续，按 C 可切换设备");
                return;
            }
            if (state == Phase.Launch || state == Phase.Return)
            {
                if (caption.activeSelf) caption.SetActive(false);
                return;
            }

            switch (state)
            {
                case Phase.Summon:
                    if (game.Swords == 0 && game.Age > 4 && game.Clock - input.Right.Seen > .75f)
                        Words("请抬起右掌", "掌心朝前，C 换镜头，M 校正方向");
                    else if (game.Swords == 0)
                        Words("右掌引剑", "从 1 号球起，顺时针扫一圈");
                    else if (game.Clock - input.Right.Seen > .66f)
                        Words("请将右掌移回画面", "跟随金色光圈，继续凝聚剑阵");
                    else Words("顺时针聚剑", "用右掌依次扫过亮起的光球");
                    break;
                case Phase.Dispersed:
                    Words("剑阵未成", "收掌凝神，从第一把剑重新开始");
                    break;
                case Phase.SwordsReady:
                    Words("剑阵已成", "任一掌收至胸前，再前推放剑");
                    break;
                case Phase.Incoming:
                    if (game.Formed) Words("护盾已成", "等待飞剑撞盾，暂勿推掌");
                    else if (game.Red == red.Length) Words("左掌已成", "右掌沿蓝线继续，扫过剩余光球");
                    else if (game.Blue == blue.Length) Words("右掌已成", "左掌沿红线继续，扫过剩余光球");
                    else Words("双手画太极", "左红右蓝，从 1 沿箭头画弧");
                    break;
                case Phase.Hit:
                    Words("飞剑破阵", "左手对准红 1，右手对准蓝 1");
                    break;
                case Phase.Arrest:
                    Words("定", "飞剑入阵");
                    break;
                case Phase.Counter:
                    Words("飞剑已定", "任一掌收至胸前，再前推弹反");
                    break;
                case Phase.Victory:
                    Words("乾坤逆转", "右掌停在金环内再战一局    ·    Esc 退出");
                    break;
            }
        }
    }
}
