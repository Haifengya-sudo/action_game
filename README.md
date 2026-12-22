# 燕岚 · 影斗（YanLan: Shadow Duel）

Unity 6（URP）第三人称 3D 动作游戏：在断崖擂台上徒手击败三波“影分身”和首领“影岚”。
三连击、重击崩掌、翻滚无敌帧、气满必杀旋风腿；动画、音效、配乐全部由代码生成。

操作、玩法和修改方法见 [Assets/YanLanGame/README.md](Assets/YanLanGame/README.md)。

## 云端打包（不需要在本地安装 Unity 编辑器）

仓库自带 GitHub Actions 工作流 `.github/workflows/build-windows.yml`（GameCI）。它**只能手动触发**，推送代码不会运行，也不消耗额度。

**一次性准备：许可证（只需要 Unity Hub）**
1. 在 Unity Hub 登录你的 Unity 账号，打开 **偏好设置（Preferences）→ 许可证（Licenses）→ 添加（Add）→ 获取免费个人版许可证**。即使列表里已经有许可证，也点一次“添加”。
2. 打开 `C:\ProgramData\Unity\Unity_lic.ulf`（ProgramData 是隐藏文件夹，需要在资源管理器里显示隐藏项目），复制全部内容。
3. 在 GitHub 仓库 **Settings → Secrets and variables → Actions → New repository secret** 添加三个机密：
   - `UNITY_LICENSE`：上一步复制的文件内容
   - `UNITY_EMAIL`：Unity 账号邮箱
   - `UNITY_PASSWORD`：Unity 账号密码
4. 复制完 `.ulf` 后在 Unity Hub 退出登录，把个人版席位还给云端使用。

**打包**
1. 仓库页面 → **Actions** → **Build YanLan (Windows)** → **Run workflow**。
2. 云端会依次：启用 Input System → 创建 URP → 生成竞技场场景 → 打包 Windows 64 位。
3. 完成后在这次运行的页面底部 **Artifacts** 下载 `YanLanShadowDuel-Windows`，解压后运行 `YanLanShadowDuel.exe`。
4. 勾选了 “commitGenerated”（默认勾选）时，云端生成的 `ProjectSettings/`、`.meta`、场景和预制体会自动提交回仓库。

## 本地打开（可选）

本仓库就是一个完整的 Unity 工程，可以直接用 Unity Hub 打开。

1. 在 Unity Hub 安装 **Unity 6.3 LTS**（工程指定 `6000.3.15f1`，其他 6000.3.x 版本也可以，Hub 会提示切换）。
2. 克隆仓库，在 Unity Hub 里选 **Add → Add project from disk**，选择仓库根目录。
3. 首次打开会自动下载包（URP、Input System、uGUI）。
   - 如果弹出 Input System 的提示 “Do you want to enable the backends?”，点 **Yes**，编辑器会重启一次。
   - 编辑器脚本会自动创建 URP 渲染管线资源（`Assets/YanLanGame/Settings/`）并设为默认；也可以手动点菜单 **YanLan → 修复渲染管线设置**。
4. 菜单 **YanLan → 一键生成竞技场场景**，然后点 **Play**。

## 本地首次打开后请提交一次

（如果已经用云端打包并勾选了 commitGenerated，这一步会自动完成。）Unity 第一次打开时会生成这些文件，请把它们提交回仓库：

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
  Editor/   编辑器脚本（一键生成场景、自动配置 URP、云端构建入口 CIBuild）
  Tools~/   动作编辑与预览的 Python 工具（Unity 不导入）
Packages/manifest.json          依赖包
ProjectSettings/ProjectVersion.txt  Unity 版本
.github/workflows/build-windows.yml  云端打包工作流（手动触发）
```
