# 燕岚 · 影斗（YanLan: Shadow Duel）

Unity 6（URP）第三人称 3D 动作游戏：在断崖擂台上徒手击败三波“影分身”和首领“影岚”。
三连击、重击崩掌、翻滚无敌帧、气满必杀旋风腿；动画、音效、配乐全部由代码生成。

详细说明（操作、玩法、如何修改）见 [Assets/YanLanGame/README.md](Assets/YanLanGame/README.md)。

## 快速开始

1. 用 **Unity 6（6000.x）** 新建项目，模板选 **Universal 3D（URP）**。
2. `Project Settings > Player > Active Input Handling` 选 **Input System Package (New)** 或 **Both**。
3. 把本仓库的 `Assets/YanLanGame` 文件夹复制到项目的 `Assets/` 下。
4. 菜单 **YanLan → 一键生成竞技场场景**，然后点 Play。

## 目录

```
Assets/YanLanGame/
  Models/   YanLan_Unity.fbx
  Scripts/  运行时脚本
  Editor/   一键生成场景的编辑器脚本
  Tools~/   动作编辑与预览的 Python 工具（Unity 不导入）
```
