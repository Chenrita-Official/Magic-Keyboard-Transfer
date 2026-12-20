# Magic Keyboard Transfer

[下载最新正式版](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/latest) · [全部版本](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases)

v1.1.0 默认开启自动更新，可在托盘右键菜单中关闭。安装包未签名。安装前请阅读[运行行为与隐私](#运行行为与隐私)，包括本机应用检测和卸载提醒。

<details>
<summary>版本与下载</summary>

| 版本 | 主要功能 | Windows |
| --- | --- | --- |
| [v1.1.0](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/tag/v1.1.0) | 托盘菜单淡出动画与自动更新 | [安装包](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/download/v1.1.0/MagicKeyboardTransfer-1.1.0-Setup.exe) |
| [v1.0.8](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/tag/v1.0.8) | Windows 稳定版 | [安装包](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/download/v1.0.8/MagicKeyboardTransfer-1.0.8-Setup.exe) |
| [v1.0.7](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/tag/v1.0.7) | 虚拟桌面切换 | [安装包](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/download/v1.0.7/MagicKeyboardTransfer-1.0.7-Setup.exe) |
| [v1.0.6](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/tag/v1.0.6) | 任务视图与窗口快捷键 | [安装包](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/download/v1.0.6/MagicKeyboardTransfer-1.0.6-Setup.exe) |
| [v1.0.5](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/tag/v1.0.5) | 菜单点击反馈 | [安装包](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/download/v1.0.5/MagicKeyboardTransfer-1.0.5-Setup.exe) |
| [v1.0.4](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/tag/v1.0.4) | 动态图标开关 | [安装包](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/download/v1.0.4/MagicKeyboardTransfer-1.0.4-Setup.exe) |
| [v1.0.3](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/tag/v1.0.3) | 动态托盘状态 | [安装包](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/download/v1.0.3/MagicKeyboardTransfer-1.0.3-Setup.exe) |
| [v1.0.2](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/tag/v1.0.2) | 磨砂菜单与系统强调色 | [安装包](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/download/v1.0.2/MagicKeyboardTransfer-1.0.2-Setup.exe) |
| [v1.0.1](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/tag/v1.0.1) | 托盘菜单定位修复 | [安装包](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/download/v1.0.1/MagicKeyboardTransfer-1.0.1-Setup.exe) |
| [v1.0.0](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/tag/v1.0.0) | 首个 Windows 安装版 | [安装包](https://github.com/Chenrita-Official/Magic-Keyboard-Transfer/releases/download/v1.0.0/MagicKeyboardTransfer-1.0.0-Setup.exe) |

</details>

Windows 10 / 11 托盘工具。用 Caps Lock 切换中英文，用 Ctrl 和方向键切换虚拟桌面。右键托盘图标可以设置登录启动、动态托盘图标或退出程序。

![默认、转换中、大写锁定和大写锁定转换中四种状态](assets/status103.png)

## 快捷键

| 按键 | 操作 |
| --- | --- |
| 轻按 Caps Lock | 在支持的中文输入法内切换中英文。大写锁定时先解锁 |
| 长按 Caps Lock 约 400 毫秒、或 Shift + Caps Lock | 切换大写锁定 |
| Ctrl + 空格 | 切回上次使用的输入源，按住 Ctrl 连按空格继续轮换 |
| Ctrl + 左 Alt + 空格、Ctrl + Shift + 空格 | 顺向、逆向切换输入源 |
| Ctrl + ↑ | 打开任务视图 |
| Ctrl + ← / → | 切换虚拟桌面，覆盖按词移动光标，同时拦截 Win + Ctrl + ← / → |
| Alt + M | 最小化当前窗口 |
| Alt + Shift + Q | 请求关闭当前应用，可能同时关闭同一进程的多个窗口 |

输入法和应用对快捷键的支持各有差异。程序会尝试保留单按 Shift 前的中英文状态。退出托盘程序即可停止键位映射。

## 运行行为与隐私

- 程序通过全局键盘钩子识别按键组合，不保存打字内容。菜单打开时读取菜单区域的屏幕图像，在内存中模糊处理，关闭时释放。
- 启动及运行期间会在本机检查已安装应用，每小时读取卸载注册表项并通过 PowerShell 查询应用包。检测到特定应用时可能提示卸载，经用户确认后执行。此功能默认启用，没有单独关闭提醒的开关。
- 用户偏好保存在当前用户注册表中。程序本身不向远端上传按键、截图或应用清单。

## 从源码构建

在 Windows 上安装 .NET Framework 4.8，在项目根目录打开 PowerShell 运行以下命令。安装包通过 GitHub Releases 分发。

```powershell
.\build.ps1 -AppOnly
& ".\dist\Magic Keyboard Transfer.exe"
```

制作当前用户安装包需要 Inno Setup 6（使用 6.4.3 测试过原始安装脚本）。安装时包含日语及韩语语言文件。运行以下命令，生成文件位于 dist 目录。

```powershell
.\build.ps1 -ISCC "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
```

生成的程序默认没有数字签名。已安装版本可在 Windows 设置的「应用」中卸载。

## 使用许可

源码公开，仅限非商业、非营利用途。禁止商业使用和任何形式的盈利。修改和再分发须保留相同限制。详见 [LICENSE](LICENSE)。

[简体中文安装器翻译](https://github.com/jrsoftware/issrc/blob/is-6_4_3/Files/Languages/Unofficial/ChineseSimplified.isl) 来自 Inno Setup 项目，由原作者维护，适用其原有许可。

