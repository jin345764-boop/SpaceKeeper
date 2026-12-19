# SpaceKeeper · 空间管家

Windows 本地磁盘管理工具，支持应用缓存扫描、大文件筛选、空间地图、文件迁移和深浅主题。

**[下载 Windows 免安装版](https://github.com/jin345764-boop/SpaceKeeper/releases/latest/download/SpaceKeeper-Windows.zip)** · [查看所有版本](https://github.com/jin345764-boop/SpaceKeeper/releases)

## 使用说明

适用于 Windows 10 / 11 桌面环境，建议 .NET Framework 4.8。解压后双击空间管家.exe。无需安装，日常扫描无需管理员权限。此版本没有代码签名。
应用在本机扫描，不上传文件。外观偏好保存在当前用户的 Local 应用数据目录 SpaceKeeper 中。

### 缓存清理

首次打开会列出检测到的非空缓存，默认勾选。右键查看清理路径，取消不需要清理的项目。先关闭相关应用，暂停软件安装。点击一键清理会直接删除选中的缓存，不经过回收站，之后可能需要联网重新加载。
识别常见 Chromium 浏览器、使用相同缓存结构的桌面应用、Firefox、npm、pip 等。特殊安装位置和自定义缓存目录可能无法识别。没有匹配项时可用深度清理和空间地图查看。

### 深度清理

按本机实际情况列出专项和应用目录，应用占用为只读参考，与专项统计可能重叠，不能相加当作可释放量。星号表示有路径被跳过。检查当前用户目录与其他本地固定盘的 100 MB 以上文件，跳过部分系统、工程、云端和链接目录。手动确认后再移入回收站。关闭休眠会影响快速启动，需要管理员确认。

### 空间地图和文件迁移

选择已就绪的本地固定盘查看分布。系统文件和应用程序请勿直接删除。迁移需要另一块本地盘或分区，逐个复制校验后直接删除对应原件。旧路径会失效，正在引用的素材请先备份并重新关联。

## 从源码构建

在装有 .NET Framework 4.8 的 Windows 上进入项目目录，在 PowerShell 中运行

~~~powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /codepage:65001 /optimize+ /target:winexe /out:SpaceKeeper.exe /reference:Microsoft.VisualBasic.dll Cleaner.cs Deep.cs Large.cs Look.cs Machine.cs Move.cs
~~~

Test.cs 是独立的测试入口，不需要编入正式程序。测试会扫描当前电脑并在终端输出本地应用占用信息，分享测试日志前请检查隐私。
