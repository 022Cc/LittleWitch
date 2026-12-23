# LittleWitch · 小女巫

一款以小女巫为主角的 2D 类银河恶魔城游戏。用星杖近战、闪避和蹬墙穿越关卡，召唤面具魔燕击中远处的机关，或让重拳击碎特殊岩壁。

## 在 Unity 里试玩

1. 用 Unity Hub 打开仓库中的 [U2D_2026.9.5_](U2D_2026.9.5_/) 文件夹。工程使用 Unity **6000.0.2f1**。
2. 首次打开时请联网，等待 Unity 通过 OpenUPM 还原 YooAsset 3.0.7 并导入资源。
3. 在 Project 窗口打开 [Main.unity](U2D_2026.9.5_/Assets/Scenes/Main.unity)，按 Play 进入主菜单，选择「新游戏」或「继续游戏」。编辑器使用 YooAsset 模拟模式，无需预先构建资源包。

## 关卡与代码

[World](U2D_2026.9.5_/Assets/Scenes/World.unity) 管理玩家、镜头和区域切换。可直接在编辑器试玩[森林](U2D_2026.9.5_/Assets/Scenes/Forest.unity)、[枯水城](U2D_2026.9.5_/Assets/Scenes/City.unity)、[岩石圈](U2D_2026.9.5_/Assets/Scenes/Rock.unity)和[沙漠](U2D_2026.9.5_/Assets/Scenes/Desert.unity)。单独测试战斗可打开[蘑菇 Boss](U2D_2026.9.5_/Assets/Scenes/MushroomQueen.unity)或[练习场](U2D_2026.9.5_/Assets/Scenes/SpellPractice.unity)。

[通用框架](U2D_2026.9.5_/Assets/Framework/) · [游戏逻辑](U2D_2026.9.5_/Assets/Game/Runtime/) · [编辑器工具](U2D_2026.9.5_/Assets/Game/Editor/) · [测试](U2D_2026.9.5_/Assets/Game/Tests/Editor/)
