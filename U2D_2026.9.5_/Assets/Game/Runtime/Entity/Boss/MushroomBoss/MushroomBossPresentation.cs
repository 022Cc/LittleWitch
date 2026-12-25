using LittleWitch.Game.Core;
using LittleWitch.Game.Manager.Audio;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.Manager.Camera;
using UnityEngine;
using static UnityEngine.Object;
using static LittleWitch.Game.Entity.Boss.MushroomBoss.MushroomBossAttacks;
using static LittleWitch.Game.Entity.Boss.MushroomBoss.MushroomBossBattle;

namespace LittleWitch.Game.Entity.Boss.MushroomBoss
{
    internal sealed class MushroomBossPresentation
    {
        readonly Transform transform;
        readonly Camera arenaCamera;
        readonly SpriteRenderer queen, effects, stage;
        readonly PlayerController player;
        readonly bool forestBody;
        readonly float ground;
        readonly float diveRadius, frenzyThreshold;
        readonly int maxHealth;
        public MushroomBossHitFeedback Contact { get; }
        const float Baseline = 559f / MushroomBossDance.Ppu;
        const float Width = 1280, Height = 720;
        static readonly Vector2 DesignSize = new(Width, Height);
        static readonly Color Ink = new(0.06f, 0.035f, 0.13f, 0.92f);
        public static readonly Color Cream = new(1, 0.93f, 0.79f);
        public static readonly Color Gold = new(1, 0.79f, 0.43f);
        public static readonly Color Mint = new(0.41f, 1, 0.91f);
        static readonly Color Rose = new(1, 0.21f, 0.38f);

        GUIStyle label;
        Font font;
        bool hints = true, debug;
        float lagHp;
        readonly CameraManager fixedCamera;
        SpriteRenderer bossShadow, witchShadow;
        Texture2D shadowMap;
        Sprite shadowSprite;
        Sprite markerSprite;
        Transform marker;
        SpriteRenderer line, leftTip, rightTip, centerTip;
        float viewScale, left, top;

        public MushroomBossPresentation(MushroomBossBattle scene, bool forest)
        {
            player = scene.player;
            forestBody = forest;
            ground = scene.Arena.Ground;
            transform = scene.transform;
            queen = scene.queen;
            effects = scene.effects;
            stage = scene.stage;
            arenaCamera = scene.arenaCamera;
            diveRadius = scene.diveRadius;
            maxHealth = scene.maxHealth;
            frenzyThreshold = scene.frenzyThreshold;
            // F13 的相机由 World 持有，只在独立场景绑定固定机位。
            if (!player.InForest) fixedCamera = new CameraManager(arenaCamera, DesignSize);
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 32);
            shadowMap = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int i = 0; i < 64; i++)
                for (int j = 0; j < 64; j++)
                {
                    float r = new Vector2(i - 31.5f, j - 31.5f).magnitude / 32;
                    shadowMap.SetPixel(i, j, new Color(0.08f, 0.025f, 0.18f, 0.66f * Mathf.Clamp01(1 - r * r)));
                }
            shadowMap.Apply();
            shadowSprite = Sprite.Create(shadowMap, new Rect(0, 0, 64, 64), Vector2.one * 0.5f, 64);
            bossShadow = Shadow("Boss shadow");
            witchShadow = Shadow("Witch shadow");
            marker = new GameObject("Dive landing zone").transform;
            marker.SetParent(transform);
            var white = Texture2D.whiteTexture;
            markerSprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height),
                Vector2.one * 0.5f, white.width, 0, SpriteMeshType.FullRect);
            MarkerPart("Outline", 0, 0.12f, -9).color = Ink;
            line = MarkerPart("Landing", 0, 0.0625f, -8);
            leftTip = MarkerPart("Left", -diveRadius, 0.15f, -7);
            rightTip = MarkerPart("Right", diveRadius, 0.15f, -7);
            centerTip = MarkerPart("Lock", 0, 0.15f, 3);
            centerTip.transform.localRotation = Quaternion.Euler(0, 0, 45);
            centerTip.transform.localPosition = Vector3.up * 0.16f;
            Contact = new MushroomBossHitFeedback(transform, queen, scene.melee, markerSprite);
        }

        public void Pose(MushroomBossDance.Frame frame, float x, float y, int direction)
        {
            queen.transform.position = new Vector3(x, ground + y + Baseline);
            queen.flipX = effects.flipX = direction < 0;
            queen.sprite = frame.body;
            effects.sprite = frame.effect;
        }

        public void Dispose()
        {
            Contact.Dispose();
            Destroy(shadowSprite);
            Destroy(markerSprite);
            Destroy(shadowMap);
            Destroy(font);
        }

        SpriteRenderer MarkerPart(string title, float offset, float height, int order)
        {
            var part = new GameObject(title).AddComponent<SpriteRenderer>();
            part.transform.SetParent(marker, false);
            part.sprite = markerSprite;
            part.sortingOrder = forestBody && order < 0 ? order + 5 : order;
            part.transform.localPosition = Vector3.right * offset;
            part.transform.localScale = new Vector3(offset == 0 ? 2 * diveRadius : height, height, 1);
            if (offset != 0) part.transform.localRotation = Quaternion.Euler(0, 0, 45);
            return part;
        }

        SpriteRenderer Shadow(string title)
        {
            var sprite = new GameObject(title).AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(transform);
            sprite.sortingOrder = forestBody ? -4 : -20;
            sprite.sprite = shadowSprite;
            return sprite;
        }

        public void Impact()
        {
            fixedCamera?.Impact();
            CoreEntry.Audio?.PlayBattle(AudioCue.Slam, .7f);
        }

        public void Cue(Step action)
        {
            // Lost 是主角受击的镜头反馈，扣血声只由 PlayerController 发出。
            if (action == Step.Lost) fixedCamera?.Impact();
            else if (action == Step.Stumble)
                CoreEntry.Audio?.PlayBattle(AudioCue.BossStumble, .82f);
            // 蓄力的一次扫风跨入旋转。俯冲只在锁定时收到 Spin 提示，起跳不叠播。
            else if (action is Step.WindUp or Step.Combo)
                CoreEntry.Audio?.PlayBattle(AudioCue.BossSweep, .65f);
            else if (action is Step.Stomp or Step.Spin)
                CoreEntry.Audio?.PlayBattle(AudioCue.BossSweep, .48f);
            else if (action is Step.Walk or Step.Finale or Step.Won)
                CoreEntry.Audio?.PlayBattle(AudioCue.Hat, .6f);
        }

        public void ReadShortcuts(PlayerInputReader input)
        {
            if (input.HintsPressed) hints = !hints;
            if (input.DebugPressed) debug = !debug;
        }

        public void ResetPresentation(MushroomBossChoreography sequence, MushroomBossAttacks attacks, MushroomBossMelee receiver)
        {
            lagHp = maxHealth;
            stage.color = Color.white;
            Present(sequence, attacks, receiver, reset:true);
        }

        public void Hit(bool heavy) => fixedCamera?.Hit(heavy);

        public void Present(MushroomBossChoreography sequence, MushroomBossAttacks attacks, MushroomBossMelee receiver, bool reset = false)
        {
            bool warning = attacks.DiveWarning(sequence);
            marker.gameObject.SetActive(warning);
            if (warning)
            {
                marker.position = new Vector3(attacks.TargetX, ground + 0.05f);
                centerTip.transform.localScale = Vector3.one * (attacks.Locked ? 0.21f : 0.13f);
                centerTip.color = line.color = leftTip.color = rightTip.color = attacks.Locked ? Rose : Gold;
            }
            fixedCamera?.Tick(snap:reset);
            Rect view = CameraManager.Fit(Screen.width,Screen.height,DesignSize);
            viewScale = view.width/Width;
            left = view.x;
            top = view.y;
            bossShadow.transform.position = new Vector3(sequence.X, ground);
            witchShadow.transform.position = new Vector3(player.Position.x, ground);
            bossShadow.transform.localScale = new Vector3(2.6f - 0.28f * sequence.Y, 0.28f, 1);
            witchShadow.transform.localScale = new Vector3(1.12f - 0.2f * (player.Position.y - ground), 0.16f, 1);
            Contact.SyncFlash(queen);
            stage.color = Color.Lerp(stage.color, sequence.Frenzy ? new Color(1, 0.72f, 0.87f) : Color.white, Time.deltaTime * 3);
            lagHp = Mathf.MoveTowards(lagHp, receiver.Health, Time.deltaTime * 12);
        }

        static void Fill(float x, float y, float w, float h, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        static void Diamond(float x, float y, float size, Color color)
        {
            var saved = GUI.matrix;
            var pivot = new Vector3(x, y, 0);
            GUI.matrix = saved * Matrix4x4.TRS(pivot, Quaternion.Euler(0, 0, 45), Vector3.one)
                * Matrix4x4.Translate(-pivot);
            Fill(x - size / 2, y - size / 2, size, size, color);
            GUI.matrix = saved;
        }

        void Text(string message, float center, float y, int size, Color color)
        {
            label.fontSize = size;
            var rect = new Rect(center - Width / 2, y - 24, Width, 48);
            label.normal.textColor = Ink;
            rect.y += 2;
            GUI.Label(rect, message, label);
            rect.y -= 2;
            label.normal.textColor = color;
            GUI.Label(rect, message, label);
        }

        // 战斗 UI 使用 1280 × 720 设计坐标，世界标记跟随实际镜头投影。
        Vector2 Project(Vector2 world)
        {
            Vector3 screen = arenaCamera.WorldToScreenPoint(world);
            return new Vector2((screen.x-left)/viewScale,(Screen.height-screen.y-top)/viewScale);
        }

        void Box(Bounds b, Color c)
        {
            c.a = 0.45f;
            Vector2 min = Project(b.min), max = Project(b.max);
            Fill(min.x,max.y,max.x-min.x,min.y-max.y,c);
        }

        public void Draw(MushroomBossChoreography sequence, MushroomBossAttacks attacks, MushroomBossMelee receiver, bool frozen)
        {
            var step = sequence.Current;
            float elapsed = sequence.Elapsed;
            int hp = receiver.Health;
            float safeTime = attacks.SafeTime, invulnerability = attacks.Invulnerability;
            if (Event.current.type != EventType.Repaint || viewScale <= 0 || (player && player.ReadingMap)) return;
            label ??= new GUIStyle(GUI.skin.label) { font = font, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            var saved = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(left, top), Quaternion.identity, Vector3.one * viewScale);

            if (!frozen && attacks.DiveWarning(sequence) && attacks.Locked && hints)
            {
                Vector2 target = Project(new Vector2(attacks.TargetX,ground));
                Text("冲刺！", Mathf.Clamp(target.x,50,Width-50),target.y-145,22,Cream);
            }
            if (debug)
            {
                Box(sequence.Hurtbox, Gold);
                Box(attacks.Witch, Mint);
                if (player.Combo.Active) Box(player.Swing, Color.cyan);
                if (attacks.SpinActive(sequence)) Box(attacks.SpinBox(sequence.X), Rose);
                if (step == Step.Dive && attacks.Locked && elapsed < ImpactTime + 0.07f) Box(attacks.DiveBox, Rose);
                if (attacks.WaveActive && !sequence.Ended) { Box(attacks.Crest(-1), Rose); Box(attacks.Crest(1), Rose); }
                Text($"第 {sequence.Round} 轮   {sequence.Used}/3   {step}   {elapsed:F2}s     HP {hp}/{maxHealth}", 640, 28, 16, Cream);
            }

            if (safeTime > 0 && !sequence.Ended)
            {
                Vector2 point = Project(player.Position);
                Fill(point.x - 24, point.y - 86, 48 * safeTime / invulnerability, 4, Mint);
                Fill(0, 0, Width, Height, new Color(1, 0, 0.1f, Mathf.Max(0, safeTime - invulnerability + 0.16f)));
            }

            // 冲刺进度跟随右上角操作提示，给多行生命留出空间。
            Fill(1005, 64, 165, 9, Ink);
            Fill(1007, 66, 161 * player.DodgeReady, 5, Mint);
            string shortcuts = player.Input.Device switch
            {
                PromptDevice.PlayStation => "Share 提示    R3 判定    长按 Options 重试",
                PromptDevice.Gamepad => "View 提示    RS 判定    长按 Menu 重试",
                _ => "F1  提示     F2  判定     R  重试"
            };
            if (forestBody) shortcuts = shortcuts.Replace("重试", "回 F12");
            Text(shortcuts, 1088, 42, 16, Cream);
            Text(sequence.Frenzy ? "蘑菇 Boss    ·    狂 舞" : "蘑菇 Boss    ·    序 舞", 640, 612, 21, Cream);
            Fill(224, 635, 832, 18, Ink);
            Fill(226, 636, 828, 15, Gold);
            Fill(228, 637, 824, 13, Ink);
            Fill(230, 639, 820 * lagHp / maxHealth, 9, Cream);
            Fill(230, 639, 820f * hp / maxHealth, 9, sequence.Frenzy ? new Color(1, 0.36f, 0.13f) : Rose);
            Diamond(225, 644, 17, Gold);
            Diamond(1055, 644, 17, Gold);
            Diamond(230 + 820 * frenzyThreshold, 644, 9, Cream);

            if (step == Step.Ready || hints)
            {
                string controls = player.Input.Device switch
                {
                    PromptDevice.PlayStation => "左摇杆 / 十字键 移动     × 跳跃     R1 冲刺     □ 上挑，举杖时再按下劈",
                    PromptDevice.Gamepad => "左摇杆 / 十字键 移动     A 跳跃     RB 冲刺     X 上挑，举杖时再按下劈",
                    _ => "A / D   移动       空格   跳跃       左 Shift   冲刺       J / 左键   上挑，举杖时再按下劈"
                };
                Text(controls, 640, 684, 17, Cream);
            }

            string prompt = frozen && !sequence.Ended ? "调试木桩    蘑菇 Boss 已冻结" : Prompt(step, elapsed, sequence.PhaseTime);
            if (prompt != null)
            {
                float centerY = step == Step.Ready || sequence.Ended ? 235 : 102;
                float centerX = step != Step.Dive ? 640 : attacks.ApexX < 0 ? 935 : 345;
                Fill(centerX - 168, centerY - 24, 336, 48, Ink);
                Diamond(centerX - 168, centerY, 12, Gold);
                Diamond(centerX + 168, centerY, 12, Gold);
                Text(prompt, centerX, centerY, 22, Cream);
            }
            GUI.matrix = saved;
        }

        string Prompt(Step step, float elapsed, float phaseTime)
        {
            if (forestBody && step == Step.Lost) return "挑战失败    返回 F12";
            if (forestBody && step == Step.Ready) return "F13    移动或跳跃开始战斗";
            if (forestBody && step == Step.Won) return "已击败蘑菇 Boss";
            if (step == Step.Ready)
                return player.Input.Device switch
                {
                    PromptDevice.PlayStation => "按 × 或移动，开始共舞",
                    PromptDevice.Gamepad => "按 A 或移动，开始共舞",
                    _ => "按空格或移动，开始共舞"
                };
            if (step == Step.Won || step == Step.Lost)
            {
                string retry = player.Input.Device switch
                {
                    PromptDevice.PlayStation => "长按 Options 再战",
                    PromptDevice.Gamepad => "长按 Menu 再战",
                    _ => "R 再战"
                };
                return (step == Step.Won ? "谢幕  ·  胜利    " : "挑战失败    ") + retry;
            }
            if (step == Step.Finale) return "最后一支舞";
            if (phaseTime > 0) return "第二幕  ·  狂舞";
            if (!hints) return null;
            if (step == Step.WindUp || step == Step.Spin || (step == Step.Combo && elapsed < 0.87f))
                return "旋转突进   ·   拉开距离";
            if ((step == Step.Stomp && elapsed < 1.15f) ||
                (step == Step.Combo && elapsed >= 1.26f && elapsed < 2.41f))
                return "靴尖到顶   ·   看距离起跳";
            if (step == Step.Dive && elapsed < LockTime) return "旋转飞扑   ·   变红后冲刺";
            if (step == Step.Dizzy) return "眩晕   ·   普攻伤害提升";
            return null;
        }
    }
}
