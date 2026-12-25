using LittleWitch.Game.Core;
using LittleWitch.Game.Data.Save;
using LittleWitch.Game.Entity.Boss.MushroomBoss;
using LittleWitch.Game.Entity.Player;
using LittleWitch.Game.UI.Main;
using LittleWitch.Game.World;
using LittleWitch.Game.World.Region.City;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LittleWitch.Game.Editor
{
    internal sealed class EditorDebugPanel : EditorWindow
    {
        PlayerController player;
        WorldController route;
        MushroomBossBattle queen;
        PlayerVitals vitals;
        CityController city => route ? route.City : null;
        string[] rooms;
        int destination;
        Vector2 scroll;
        [System.NonSerialized] bool active, practice;

        [MenuItem("Little Witch/调试面板")]
        static void Open()
        {
            var panel = GetWindow<EditorDebugPanel>("小女巫调试");
            panel.minSize = new Vector2(300, 280);
        }

        void OnEnable()
        {
            EditorApplication.playModeStateChanged += PlayChanged;
            SceneManager.activeSceneChanged += SceneChanged;
        }

        void OnDisable()
        {
            EditorApplication.playModeStateChanged -= PlayChanged;
            SceneManager.activeSceneChanged -= SceneChanged;
            Detach();
        }

        void PlayChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode) EditorDebugTime.Release(true);
            Detach();
        }

        void SceneChanged(Scene previous, Scene next) => Detach();

        void Detach()
        {
            StopDebug();
            player = null;
            queen = null;
            route = null;
            vitals = null;
            rooms = null;
        }

        void StopDebug()
        {
            if (!active) return;
            active = false;
            if (player) player.DebugInvincible = false;
            vitals.DebugHealth = vitals.DebugMana = false;
            if (queen) queen.DebugFrozen = false;
            EditorDebugGizmos.Hide();
            EditorDebugTime.Release();
            if (route && route.DebugParty != null)
            {
                route.DebugParty.NoCooldown = false;
                // 只收起本次调试带出的练习墙，保留原有训练状态。
                if (practice) city?.HideHeavyPractice();
            }
            practice = false;
            // 不撤销存档保护。跳房、解锁和战果已经改变本局模型。
        }

        // 仅随窗口低频更新，场景绑定成功后不再搜索对象。
        void OnInspectorUpdate()
        {
            if (!Application.isPlaying) return;
            if (!ReferenceEquals(player, null) && !Ready) Detach();
            if (!player && CoreEntry.Current && !CoreEntry.Current.Session.GameplayBlocked) Bind();
            if (route && !ReferenceEquals(queen, route.DebugBattle))
            {
                queen = route.DebugBattle;
                if (EditorDebugGizmos.Visible)
                {
                    EditorDebugGizmos.Hide();
                    EditorDebugGizmos.Show(player, route, queen);
                }
            }
            if (active && !SaveGame.IsDebug) StopDebug();
            if (EditorDebugGizmos.Visible) EditorDebugGizmos.BindBattle();
            Repaint();
        }

        bool Ready => CoreEntry.Current && player && player.isActiveAndEnabled && vitals != null && player.DebugVitals == vitals &&
            player.gameObject.scene == SceneManager.GetActiveScene();

        void Bind()
        {
            var scene = SceneManager.GetActiveScene();
            var found = FindFirstObjectByType<PlayerController>();
            if (!found || !found.isActiveAndEnabled || found.gameObject.scene != scene || found.DebugVitals == null) return;
            var forest = found.GetComponent<WorldController>();
            if (forest && !forest.didStart) return;

            player = found;
            vitals = player.DebugVitals;
            route = forest;
            foreach (var battle in FindObjectsByType<MushroomBossBattle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (battle.gameObject.scene == scene && battle.player == player) { queen = battle; break; }
            if (!route) return;
            queen = route.DebugBattle;
            rooms = new string[route.DebugRoomCount];
            for (int i = 0; i < rooms.Length; ++i) rooms[i] = route.DebugRoomId(i + 1);
            destination = Mathf.Clamp(route.Room - 1, 0, rooms.Length - 1);
        }

        void OnGUI()
        {
            if (!Application.isPlaying || !CoreEntry.Current)
            {
                EditorGUILayout.HelpBox("请进入 Play，再从主菜单进入关卡，或直接运行练习场、蘑菇 Boss 战。", MessageType.Info);
                return;
            }

            using var view = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = view.scrollPosition;
            bool ready = Ready;
            string slot = SaveGame.UsingTestSlot ? "测试槽" : "用户槽";
            string state = SaveGame.IsDebug ? "调试局 · 本局不保存" : "尚未启用调试";
            EditorGUILayout.LabelField($"{state}    {slot}", EditorStyles.boldLabel);
            if (ready)
            {
                DrawControls();
                EditorGUILayout.Space();
            }
            else EditorGUILayout.HelpBox("等待关卡中的主角就绪。", MessageType.Info);

            if (GUILayout.Button("清除测试档…") &&
                EditorUtility.DisplayDialog("清除测试档", "仅删除测试槽和备份，保留用户槽。", "清除", "取消"))
            {
                if (ready && SaveGame.UsingTestSlot) SaveGame.MarkDebug();
                SaveGame.ClearTestSave();
                var menu = FindFirstObjectByType<MainMenu>();
                if (menu) menu.RefreshSave();
                ShowNotification(new GUIContent("已请求清理测试档，异常见控制台"));
            }
        }

        void DrawControls()
        {
            bool blocked = EditorDebugTime.Blocked(player);
            string location = route && route.Room > 0 ? route.DebugRoomId(route.Room) : player.gameObject.scene.name;
            string status = $"{location}    生命 {player.Health}/{player.MaxHealth}";
            if (vitals.UsesMana) status += $"    法力 {player.Mana:0.#}/{player.MaxMana:0.#}";
            EditorGUILayout.LabelField(status);
            if (!active)
            {
                EditorGUILayout.HelpBox("启用后本局停止存档。退出调试会关闭开关，保留本局进度。重新开局或读档后恢复正常存档。", MessageType.Info);
                if (blocked) EditorGUILayout.LabelField("恢复游戏后可启用调试。");
                using (new EditorGUI.DisabledScope(blocked))
                    if (GUILayout.Button("启用调试"))
                    {
                        SaveGame.MarkDebug();
                        active = SaveGame.IsDebug;
                    }
                return;
            }

            if (GUILayout.Button("退出调试"))
            {
                StopDebug();
                return;
            }
            if (!SaveGame.IsDebug) { StopDebug(); return; }
            if (blocked) EditorGUILayout.HelpBox("暂停、地图或命中停顿中，恢复后可操作。", MessageType.Info);
            using (new EditorGUI.DisabledScope(blocked))
            {
                EditorGUILayout.LabelField("主角", EditorStyles.boldLabel);
                bool invincible = EditorGUILayout.Toggle("无敌", player.DebugInvincible);
                if (invincible != player.DebugInvincible) player.DebugInvincible = invincible;
                bool health = EditorGUILayout.Toggle("无限生命", vitals.DebugHealth);
                bool mana = vitals.UsesMana && EditorGUILayout.Toggle("无限法力", vitals.DebugMana);
                if (health != vitals.DebugHealth)
                {
                    if (health) vitals.Heal();
                    vitals.DebugHealth = health;
                }
                if (mana != vitals.DebugMana)
                {
                    if (mana) vitals.RecoverMana(vitals.MaxMana);
                    vitals.DebugMana = mana;
                }
                if (route) DrawRoute();
                if (queen) DrawQueen();

                EditorGUILayout.Space();
                EditorGUILayout.LabelField("观察", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                float scale = EditorGUILayout.Slider("时间倍率", Time.timeScale, .1f, 2f);
                if (EditorGUI.EndChangeCheck()) EditorDebugTime.Set(player, scale);
                if (GUILayout.Button("恢复 1 倍速")) EditorDebugTime.Set(player, 1);
            }

            bool show = EditorGUILayout.Toggle("碰撞和攻击范围", EditorDebugGizmos.Visible);
            if (show != EditorDebugGizmos.Visible)
            {
                if (show) EditorDebugGizmos.Show(player, route, queen);
                else EditorDebugGizmos.Hide();
            }
            if (show) EditorGUILayout.HelpBox("请开启视图 Gizmos。绿为碰撞，青为主角受击，黄为目标，紫为挥杖，红为蘑菇 Boss 招式。", MessageType.None);
        }

        void DrawQueen()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("蘑菇 Boss", EditorStyles.boldLabel);
            if (!queen.isActiveAndEnabled || !queen.didStart)
            {
                EditorGUILayout.LabelField("进入 F13 蘑菇 Boss 战后可冻结或重置。");
                return;
            }
            bool frozen = EditorGUILayout.Toggle("冻结 Boss", queen.DebugFrozen);
            if (frozen != queen.DebugFrozen) queen.DebugFrozen = frozen;
            if (GUILayout.Button("重置 Boss 战")) queen.Restart();
        }

        void DrawRoute()
        {
            var model = CoreEntry.Current.Session.Player;
            using (new EditorGUI.DisabledScope(model.Dash && model.WallJump && model.Slam))
                if (GUILayout.Button("解锁全技能 · 冲刺 / 蹬墙跳 / 下砸")) route.DebugLearnSkills();
            if (route.Desert == null)
                EditorGUILayout.LabelField("短图仅能使用该场景已接入的技能。", EditorStyles.miniLabel);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("传送", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                destination = EditorGUILayout.Popup(destination, rooms);
                if (GUILayout.Button("跳房传送", GUILayout.Width(100)))
                {
                    route.DebugRoom(destination + 1);
                    practice = false;
                }
            }
            EditorGUILayout.LabelField("跳房和岩壁练习会重设本局进度。", EditorStyles.miniLabel);
            var party = route.DebugParty;
            if (party == null || rooms.Length < 14) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("队友", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(model.RangedCompanion && model.HeavyCompanion))
                if (GUILayout.Button("解锁两位队友"))
                {
                    model.RecruitCompanion();
                    if (!model.HeavyCompanion) practice = true;
                    model.RecruitHeavy();
                    route.HideInvitation();
                }
            bool free = EditorGUILayout.Toggle("队友无冷却", party.NoCooldown);
            if (free != party.NoCooldown) party.NoCooldown = free;
            EditorGUILayout.LabelField($"远射 {party.Cooldown(false):0.0} 秒    重拳 {party.Cooldown(true):0.0} 秒");
            if (GUILayout.Button("前往 F14 · 特殊岩壁练习"))
            {
                route.DebugPractice();
                practice = true;
                destination = 13;
            }
            if (route.Room == 14 && model.HeavyCompanion && practice)
            {
                EditorGUILayout.LabelField("面向左侧岩壁，用完美重拳击碎。", EditorStyles.miniLabel);
                if (GUILayout.Button("隐藏练习岩壁"))
                {
                    city.HideHeavyPractice();
                    practice = false;
                }
            }
        }

    }
}
