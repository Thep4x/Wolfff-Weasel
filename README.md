# Wolfff

**在 Windows 上查看小狼毫的中英文状态，编辑快捷词，一键切换输入场景。**

Wolfff 是围绕 [小狼毫 Weasel](https://github.com/rime/weasel) 和 [雾凇拼音 rime-ice](https://github.com/iDvel/rime-ice) 开发的非官方桌面工具。小狼毫负责输入，雾凇拼音提供方案与词库，Wolfff 提供悬浮状态栏和图形化配置界面。三者分别安装。

**[下载 Windows 版 v0.1.0](https://github.com/Thep4x/Wolfff-Weasel/releases/download/v0.1.0/Wolfff-v0.1.0-windows.zip)** · [发布说明与 SHA-256 校验值](https://github.com/Thep4x/Wolfff-Weasel/releases/tag/v0.1.0)

[安装](#安装) · [使用指南](docs/usage.md) · [更新记录](CHANGELOG.md) · [贡献指南](CONTRIBUTING.md) · [许可证](LICENSE)

![快捷词编辑器，可为相同编码的短语指定不同候选位置](docs/phrases.png)

例如，给“收到，谢谢！”和“稍等一下，我马上回来。”都设置编码 `sd`，再用右侧箭头调整顺序。保存并重新部署后，输入 `sd` 就能按顺序选词。

| 功能 | 用法 |
| --- | --- |
| 悬浮状态栏 | 查看输入状态，从托盘或悬浮栏切换场景 |
| 输入配置 | 保存最多 10 套场景，分别设置标点、翻页、候选数和中英文切换键 |
| 快捷词与颜文字 | 分组导入导出词条，为快捷词指定第 1–99 个候选位置 |
| 外观 | 预览小狼毫配色、调整候选窗字体和布局，切换设置窗口主题 |
| 本机备份 | 将常用配置和词表导出为 ZIP，具体范围见[备份清单](docs/usage.md#配置位置和备份) |

## 皮肤预览

![外观皮肤页中的 Windows 98、像素巧克力、浅蓝紫、芋泥万圣节和夏日 ASCII](docs/themes.png)

「页面皮肤」会立即改变设置窗口的外观。要让候选窗也使用同款颜色，点击「预览输入法」，再选择「应用此皮肤并部署」。

## 安装

目标环境为 Windows 10/11、小狼毫 0.18.0+、雾凇拼音 full 和 .NET Framework 4.8。模板按雾凇拼音 2026-03-08 方案核对。使用其他版本时请检查滤镜顺序。

1. 安装 [小狼毫](https://github.com/rime/weasel/releases) 和 [雾凇拼音 full](https://github.com/iDvel/rime-ice)，确认能正常输入。先将整个小狼毫用户目录备份到其他位置。
2. 下载上方 Windows 版 ZIP，完整解压到当前用户可写的目录。请将软件目录与小狼毫用户目录分开。在解压后的项目根目录打开 Windows PowerShell，先预览模板安装计划。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\setup.ps1
```

3. 核对输出的用户目录。若识别有误，两次运行安装脚本时都加上 `-UserDir "D:\Rime"`，替换为实际路径。确认后执行下方命令。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\setup.ps1 -Apply
```

4. 脚本只复制缺失文件。**已有配置需要手动合并**，尤其是 [rime_ice.custom.yaml](tools/templates/rime_ice.custom.yaml) 中的快捷词、Lua 和 OpenCC 挂载项。请核对 `custom_punct` 位于 `ascii_composer` 前，颜文字滤镜位于 Emoji 与简繁转换之间。模板会改变部分标点和切换键行为，详见 [default.custom.yaml](tools/templates/default.custom.yaml)。
5. 从小狼毫托盘菜单重新部署，再运行 `.\tools\RimeBar.exe --manager`。双击 EXE 默认启动状态栏，单击托盘图标可进入设置。

## 从源码构建

如果使用 GitHub 的 **Code → Download ZIP** 或 Git 克隆，请在源码根目录运行下方命令，再按安装步骤预览模板。Windows 版发布包已包含编译好的程序。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build.ps1
```

## 已知限制

- 状态栏通过任务栏和系统输入状态推断当前模式，部分开关显示可能与实际状态不同。可从右键菜单重置。
- 保存自定义候选位置时，若发现已有的同名 Lua 脚本内容不同，或滤镜挂载位置冲突，会停止保存。先备份，再对照模板处理冲突。
- 更换雾凇版本前请备份。使用其他拼音方案时，部分配置项可能不适用。

## 隐私与卸载

配置和词表保存在本机。状态栏会检查前台窗口和任务栏输入指示器。游戏模式会把时间戳和前台进程名临时写入 `%TEMP%\wolfff-game-guard.txt`。程序偏好位于 EXE 旁的 `rimebar_local.ini`，异常日志位于 `%TEMP%\rimebar_error.log`。分享日志前请去除个人路径，勿上传备份压缩包。

卸载时先在快捷设置中关闭开机启动并移除已创建的快捷方式，再退出托盘程序，删除软件目录。需要撤销输入法改动时，先备份当前词条，再恢复安装前的配置、移除本次新增的挂载项和对应文件，重新部署。保留自己的用户词库。

## 授权与鸣谢

Wolfff 采用 [GNU GPL v3.0 only](LICENSE)。感谢 Rime、小狼毫与雾凇拼音的维护者。上游项目、依赖及授权范围见 [NOTICE](NOTICE.md)。
