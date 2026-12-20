# Magic Keyboard Transfer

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
- 启动及运行期间会在本机检查已安装应用，读取卸载注册表项并通过 PowerShell 查询应用包。检测到 Claude、抖音或抖音直播助手／伴侣时提示卸载。暂缓或关闭提示后一小时再次检查。确认后可调用应用卸载程序或移除相应应用包。此版本没有单独关闭提醒的开关。
- 用户偏好保存在当前用户注册表中。程序本身不向远端上传按键、截图或应用清单。

## 从源码构建

在 Windows 上安装 .NET Framework 4.8，在项目根目录打开 PowerShell 运行以下命令。仓库只提供源码和构建资源。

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
