# 燕岚 · 影斗（YanLan: Shadow Duel）

Unity 6（URP）第三人称 3D 动作游戏：在断崖擂台上徒手击败三波“影分身”和首领“影岚”。
三连击、重击崩掌、翻滚无敌帧、气满必杀旋风腿；动画、音效、配乐全部由代码生成。

操作、玩法和修改方法见 [Assets/YanLanGame/README.md](Assets/YanLanGame/README.md)。

## 打开项目

本仓库就是一个完整的 Unity 工程，可以直接用 Unity Hub 打开。

1. 在 Unity Hub 安装 **Unity 6.3 LTS**（工程指定 `6000.3.15f1`，其他 6000.3.x 版本也可以，Hub 会提示切换）。
2. 克隆仓库，在 Unity Hub 里选 **Add → Add project from disk**，选择仓库根目录。
3. 首次打开会自动下载包（URP、Input System、uGUI）。
   - 如果弹出 Input System 的提示 “Do you want to enable the backends?”，点 **Yes**，编辑器会重启一次。
   - 编辑器脚本会自动创建 URP 渲染管线资源（`Assets/YanLanGame/Settings/`）并设为默认；也可以手动点菜单 **YanLan → 修复渲染管线设置**。
4. 菜单 **YanLan → 一键生成竞技场场景**，然后点 **Play**。

## 首次打开后请提交一次

Unity 第一次打开时会生成这些文件，请把它们提交回仓库，之后用 GitHub Actions 打包时才会和本地完全一致：

- `ProjectSettings/` 下的全部设置文件（包括 Input System 设置）
- `Packages/packages-lock.json`
- 所有 `.meta` 文件
- `Assets/YanLanGame/Settings/`（URP 资源）
- `Assets/YanLanGame/Generated/`、`Prefabs/`、`Scenes/`（一键生成的材质、预制体和场景）

```
git add -A
git commit -m "Add generated Unity project settings and arena scene"
git push
```

## 目录

```
Assets/YanLanGame/
  Models/   YanLan_Unity.fbx
  Scripts/  运行时脚本
  Editor/   编辑器脚本（一键生成场景、自动配置 URP）
  Tools~/   动作编辑与预览的 Python 工具（Unity 不导入）
Packages/manifest.json          依赖包
ProjectSettings/ProjectVersion.txt  Unity 版本
```
