# PeriGlance

**Formerly PeriCell · 原名 PeriCell**

PeriGlance — All your peripheral batteries at a glance.

为 Windows 10 / 11 x64 编写的中文任务栏外设电量工具，可查看兼容的鼠标、键盘、耳机、音箱、手柄和蓝牙设备电量。

## 下载与快速开始

- [下载最新版 Windows x64 便携包（v1.2）](../../releases/latest)。在 Assets 中下载 `PeriCell-1.2-Windows-x64.zip`（更名前的原始发布文件）。
- 完整解压后双击 `PeriCell.exe`；升级前请先退出旧版。
- 支持 Windows 10 / 11 x64（.NET Framework 4.8），无需安装或管理员权限。主程序未经数字签名。
- 完整使用说明、第三方组件及许可证随下载包提供。实际读数取决于设备型号和连接方式。

## 版本历史

- **v1.2（2026-12-27）**：默认显示键鼠和耳机；增加“仅耳机和音箱”显示选项，支持兼容蓝牙耳机分项电量及充电盒显示；扩充外设适配及第三方许可说明。
- **[v1.1（2026-12-27）](../../releases/tag/v1.1)**：历史版本，保留原发布包、源码和校验信息，支持外设电量、低电量提醒、手动刷新及托盘模式。

> 版本说明：v1.2 当前发布的是 Windows 便携程序包。仓库中的 C# 源码（旧名 PeriCell）、构建脚本、测试和技术说明仍对应 v1.1；v1.2 源码待同步。GitHub 自动生成的 Source code 压缩包不包含 v1.2 对应源码。

## v1.1 源码说明

- [使用说明](使用说明.txt)；[第三方说明](第三方说明.txt)。

## 构建

在已提供 .NET Framework 4.8 的 Windows x64 上，双击 build.cmd 或在 PowerShell 中运行 .\build.ps1。输出位于 bin\PeriCell.exe。命令行选项 --quiet 表示启动后收起面板。

便携包中的 HeadsetControl 整个文件夹可放到 EXE 同一目录。没有此文件夹时，主程序会跳过专用 USB 耳机检测。第三方组件的许可证、对应源码和使用说明都随便携包提供。

## 结构

- Program.cs 负责任务栏和托盘的切换、单实例、计时、后台任务、会话锁定与 USB 热插拔。
- BandLayout.cs 根据主任务栏、应用组和通知区域的位置计算显示范围，处理全屏、缩放和窄屏。TaskbarBand.cs 在通知区域左边呈现无边框的透明 WPF 窗口，支持浅色与深色外观、鼠标操作和读数提示。它不注入 Explorer，也不重排任务栏按钮。找不到合适位置时使用 NotifyIcon。
- Model.cs 负责合并设备、去重、休眠状态、低电提醒、图标选择和本地设置。
- View.cs、Badge.cs、CatalogView.cs 实现界面、数字图标和离线搜索。
- HidTransport.cs 使用共享句柄和带超时的重叠 I/O。StandardHid.cs 只读取声明为 Battery Strength 的功能报告。
- Bluetooth.cs 通过 Windows 设备属性获取系统已知的蓝牙电量。各品牌与接收器协议在独立 C# 文件中实现。
- CatalogData.cs 是生成好的离线型号表。修改型号时可按需用 Node.js 执行 node tools/catalog.js 重新生成，普通构建不需要 Node.js。
- MakeIcon.cs.txt 是制作多尺寸图标的辅助入口。源码已包含生成好的 PeriCell.ico。

## 测试

在 PowerShell 中执行 .\tests\test.ps1。脚本使用编译器生成临时测试程序，覆盖任务栏定位、多种屏幕缩放、空间不足、全屏边界、旧版配置升级、状态合并、休眠与断开、低电量提醒、图标、离线搜索、多组模拟硬件报文以及异常输入。测试时偏好文件使用 tests\bin\test-storage。离线测试不访问实际硬件。实机结果见使用说明与应用中的兼容查询，协议适配仍需对应设备验证。

## 扩展适配器

把读数添加到 ScanResult，参数依次为稳定标识、设备名、电量、是否充电、来源和类别。新适配器在 ScanResult.Poll 注册。按型号和用途页限定请求，在读写前检查报告长度、编号和接口。仅获取电量与身份状态，过滤过期状态、回显、异常值及离线标志。带缓存的读取使用 AddCached 保留时间。用测试帧验证正常、关机、超时和非法回复等情形。

协议来源和第三方许可参阅同目录中的第三方说明及 Licenses 文件夹。

## 许可说明

第三方许可及署名保留在 `Licenses/` 与第三方说明中。仓库未额外声明 PeriGlance（原 PeriCell）原创部分的开源许可；请勿将第三方许可误当成整个项目的许可。
