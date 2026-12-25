# 燕岚 · 影斗（YanLan: Shadow Duel）

用你的 YanLan_Unity.fbx 做的第三人称 3D 动作游戏：在夕阳下的断崖擂台上，徒手击败三波“影分身”，最后一波首领是体型巨大的“影岚”。

**美术规范（Art Bible）**
1. 风格：东方武侠 × 低多边形，暖色夕阳 + 冷色轮廓光，雾气云海。
2. 调色板：墨黑 #0F0D12、朱漆红 #D12B1F、玉青 #73F2FF、宣纸白 #F5E8CC、影紫 #9E4DF2。
3. 玩家 = 玉青拖尾；敌人 = 影紫身体 + 红色眼睛，出手前身体泛红光。

---

## 安装（约 2 分钟）

1. 用 **Unity 6（6000.x）** 新建项目，模板选 **Universal 3D（URP）**。
2. 确认 **Input System** 已启用（Unity 6 模板默认就是）：
   `Edit > Project Settings > Player > Active Input Handling` 选 **Input System Package (New)** 或 **Both**。
3. 把整个 `YanLanGame` 文件夹拖进项目的 `Assets/` 目录。
4. 等编译完成后，点菜单栏 **YanLan → 一键生成竞技场场景 (Build Arena Scene)**。
5. 场景生成并自动打开后，按 **Play**。

> 菜单可以重复执行：它会重新生成 `Generated/`、`Prefabs/`、`Scenes/` 下的资源。
> 如果项目用的是 Built-in 渲染管线也能跑，只是没有后处理（泛光、调色）。

## 操作

| 动作 | 键鼠 | 手柄 |
|---|---|---|
| 移动 | WASD / 方向键（按住 Ctrl 慢走） | 左摇杆 |
| 视角 | 鼠标 | 右摇杆 |
| 轻攻击连段：刺拳 → 直拳 → 回旋踢 | 鼠标左键 / J | X（West） |
| 重击：崩掌（破霸体、击飞） | 鼠标右键 / K | Y（North） |
| 翻滚闪避（有无敌帧） | Shift / L | B（East） |
| 跳跃 | 空格 | A（South） |
| 空中招式：飞拳 / 飞脚（每次跳跃各一次，飞拳可接飞脚） | 跳起后 左键 / 右键 | 跳起后 X / Y |
| 必杀：燕旋风（气槽满时，全程无敌的范围旋风腿） | Q / U | RB / RT |
| 暂停 | Esc | Start |
| 重新开始 | R（暂停或结算时） | A（结算时） |

**连段技巧**：轻攻击可在每一招的收招阶段接下一招，也可以随时接重击；命中后能在收招时翻滚取消。打中敌人会积攒气槽。

## 玩法

- 三波敌人：3 个影分身 → 5 个影分身 → 首领“影岚” + 3 个影分身。每清一波回复 30 点气血。
- 影分身出手前身体会越来越红，最亮的瞬间就是出拳的时刻——这时翻滚可以完全躲开。
- 同一时间最多两个敌人出手，其他敌人会绕着你游走。
- 首领“影岚”蓄力时有**霸体**（轻攻击打不断），地面会出现红色预警圈：用崩掌破防，或翻滚躲开砸地。
- 胜利 / 失败后显示用时、击破数和最高连击。

## 实现说明

- **动画是程序化生成的**：模型没有自带动画，所以 `ProcRig` 直接驱动 22 根人形骨骼，动作数据在 `PoseLibrary.cs`（待机、走、跑、空中、三段连击、崩掌、旋风腿、飞拳、飞脚、翻滚、受击、击飞、倒地、胜利、敌人出拳、首领砸地，共 18 个）。`Tools~/pose_preview.png` 是这些动作套在燕岚身上的预览。
- **音效和配乐也是运行时合成的**（`ProceduralAudio.cs`）：拳风、打击、重击、铜锣、太鼓 + 古筝风格的循环配乐，不需要任何音频文件。
- 打击感：打击停顿（hit stop）、震屏、FOV 冲击、火花 / 闪光粒子、受击闪白、拳脚拖尾、终结慢动作。
- 敌人和主角用的是同一个模型，换了材质（影分身是紫黑色，首领是暗红色，体型放大 1.32 倍）。

## 想改什么

- **数值**：选中 `Prefabs/` 下的预制体，在 Inspector 里改 `Health`（血量）、`EnemyAI`（速度、伤害、攻击距离）、`PlayerController`（移动、跳跃、翻滚速度）。招式伤害在 `PlayerController.Awake()` 里。
- **波次**：`GameManager.cs` 里的 `waves` 数组。
- **调整动作**：`Tools~/poses.py` 用简单的角度描述每个姿势，改完运行 `python Tools~/gen_cs.py` 会重新生成 `PoseLibrary.cs`；`python Tools~/big.py Jab:0.13 out.png` 可以先看骨骼预览（需要 numpy、matplotlib）。`Tools~` 文件夹 Unity 会自动忽略。
- **换成 Mixamo 等真实动画**：把 FBX 的 Rig 改成 Humanoid、给角色配 Animator Controller，再把 `ProcRig` 换成驱动 Animator 的版本即可（招式判定只依赖 `ProcClip` 里的时间点，容易迁移）。

## 文件结构

```
YanLanGame/
  Models/YanLan_Unity.fbx
  Scripts/   运行时脚本（ProcRig、PlayerController、EnemyAI、GameManager、GameHUD、FX、ProceduralAudio …）
  Editor/    YanLanGameBuilder.cs（一键生成场景的菜单）
  Tools~/    动作编辑与预览的 Python 工具（Unity 不会导入）
  README.md
```
