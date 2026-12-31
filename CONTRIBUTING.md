# 参与开发

请使用独立工作目录，在 Windows PowerShell 中运行以下命令。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build.ps1 -Test
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build.ps1
git diff --check
```

测试会创建临时配置和 WPF 窗口。请在有桌面会话的 Windows 环境运行。手动部署测试应使用独立的测试用户目录。修改文件写入逻辑时，请覆盖已有文件冲突与保存失败的情况。

提交前检查 `git diff --cached`。本项目按白名单跟踪文件，新增源码或文档时请核对 .gitignore。请使用虚构词条和脱敏截图，避免提交本机配置、日志和编译产物。

提交 PR 时请说明问题、修改和验证结果。贡献按本项目 GPL-3.0-only 许可提供。
