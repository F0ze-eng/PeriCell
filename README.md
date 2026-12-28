# PeriGlance 1.4.1

Windows 10 / 11 x64 中文任务栏外设电量工具，使用 .NET Framework 4.8、WPF、Windows Forms 通知图标、SetupAPI、Windows HID 和 Windows Runtime。普通运行和构建均可离线完成。

**Formerly PeriCell · 原名 PeriCell**

PeriGlance: All your peripheral batteries at a glance.

## 下载与快速开始

- [最新版 Windows x64 便携包（v1.4.1）](../../releases/tag/v1.4.1)：下载 `PeriCell-1.4.1-Windows-x64.zip`，完整解压并运行 `PeriCell.exe`。程序内部及文件名仍使用原名。
- 升级前请完全退出旧版。Windows 10/11 x64，.NET Framework 4.8，免安装。主程序未经数字签名。
- [完整源码包](../../releases/download/v1.4.1/PeriCell-1.4.1-Source.zip)包含原始源码及离线编译所需的 Roslyn 工具二进制文件。Git 仓库不提交这些第三方构建二进制；开发构建请使用 Release 中的完整源码包。其他源码、测试及许可声明均保留。
- [使用说明](使用说明.txt) · [第三方说明](第三方说明.txt)

## 版本历史

- **[v1.4.1](../../releases/tag/v1.4.1)**：改进任务栏电量条显示，新增透明子窗口及后备独立窗口机制，改善开始菜单、搜索与托盘折叠菜单交互；新增定位、命中、重绘与销毁回归检查。
- **[v1.4](../../releases/tag/v1.4)**：新增实时刷新模式，按硬件组独立调度；改进断连、重连、蓝牙连接与分耳缓存过期处理；优化任务栏窗口层级恢复，新增连接状态、实时刷新与层级回归测试。
- **[v1.3](../../releases/tag/v1.3)**：扩展键鼠、耳机、接收器及蓝牙设备适配；添加供电状态显示；改进共用接收器型号识别、唤醒满电复核和兼容查询。同步源码及测试。
- **[v1.2](../../releases/tag/v1.2)**：默认显示键鼠和耳机、支持仅耳机和音箱模式、蓝牙耳机分项电量与充电盒；保留原便携包。
- **[v1.1](../../releases/tag/v1.1)**：保留历史发布、源码和校验值。

## 构建与测试

1. 完整解压本源码包。保留 tools、profiles 和 tests 的目录结构。在提供 .NET Framework 4.8 的 Windows x64 电脑上双击 build.cmd，也可在 64 位 PowerShell 中运行 .\build.ps1。程序生成在 bin\PeriCell.exe。以 --quiet 参数启动可收起面板。
2. 构建使用 tools\roslyn 中的 Microsoft.Net.Compilers.Toolset 4.14.0、系统 WinMetadata 和 .NET Framework 引用。无需安装 .NET SDK、Visual Studio 或 NuGet。RuntimeFiles.cs 会按需从嵌入资源载入四个运行库。
3. 在允许执行本地脚本的 PowerShell 7 中运行 .\tests\test.ps1 执行离线测试。测试应用的配置保存在 tests\bin\test-storage，不使用真实用户偏好。测试涵盖协议回复、异常输入、跨设备隔离、睡眠和充电、任务栏几何、多种缩放、配置迁移、去重、低电提醒、搜索结果和接口匹配。测试样例不进入主程序。Windows PowerShell 若禁用脚本，可直接使用 build.cmd 构建，无需修改系统策略。
4. 便携包提供可选的 HeadsetControl 文件夹，放在 EXE 所在目录即可启用部分 USB 耳机。主程序仅在遇到组件支持的接收器时启动该独立进程，使用 JSON 读取结果。原版组件、依赖、源码及相关授权随便携包提供。
5. CatalogData.cs 已生成。修改设备表后可用 Node.js 运行 node tools/catalog.js 更新。普通构建不需要 Node.js。修改设备规则时请同时增加测试，特别是型号相同但连接方式、固件、报告长度不同的情况。

## 任务栏和连接状态回归测试

加上 -Taskbar 时，DockChecks.cs 也会短暂显示一个小圆点，验证电量条所在的透明子窗口可以定位、命中、重新绘制和销毁。手动验证时，打开和关闭开始菜单、搜索及托盘折叠菜单，确认同一位置只有一组电量，左键和右键操作正常。断开所有目标外设或关闭直接显示，应清除电量条。

运行 `.\tests\test.ps1` 可离线验证设备消失、固定后断连、重连、蓝牙双链路和分耳结果过期。需要验证窗口层级时，在普通交互桌面运行 `.\tests\order.ps1`。加上 `-Taskbar` 可额外把测试程序的微小探针窗口放到主任务栏后方，测量恢复延迟。测试不移动 Windows 任务栏，也不发送键盘或鼠标输入。执行此项时请保持主任务栏可见。

## 代码结构

- LiveRefresh.cs 按硬件接口拆分实时读取。罗技 HID++ 接收器、容圆平台与 VGN、Windows 蓝牙和其余外设各自调度，同一组不并发重入。标准蓝牙电量与耗时的分耳查询彼此独立。只有当前连接的设备能合并有效分项。被动上报通过事件直接通知界面。
- 设置中的 Seconds 为 1 时启用实时模式，15、30、60、120、300 对应定时刷新。每秒检查不保证设备每秒上报。实时模式会保留协议查询间隔，外设没有响应时不显示旧电量。LiveChecks.cs 提供可控时钟、慢回包、模式切换与过期结果的离线测试。
- Program.cs 管理单实例、任务栏与托盘切换、会话、热插拔、定时和刷新任务。BandLayout.cs 计算主任务栏通知区左侧可用空间。TaskbarBand.cs 使用透明窗口，不注入 Explorer。全屏、位置不可靠或空间不足时会隐藏或回退到托盘。
- TaskbarSurface.cs 在核对主任务栏所属进程、客户区尺寸和 DPI 后，直接创建由 PeriCell 管理的透明子窗口。开始菜单和搜索提高任务栏层级时，电量条随它一起显示。程序只调整自己的窗口，不移动系统按钮，不修改 Explorer 的窗口样式。暂停、无设备或退出时销毁该窗口。
- 无法创建或定位子窗口时，保留独立窗口作为后备。BandOrder.cs 在托盘动画和面板关闭时检查该窗口的层级。只有任务栏本身覆盖条带时才尝试恢复。
- Model.cs 以最新设备列表替换上一轮读数，管理低电提醒和设置。View.cs、CatalogView.cs、Badge.cs 提供面板、离线查询和数字图标。没有目标设备时仅保留托盘程序入口。
- BluetoothLinks.cs 用 Windows 已配对设备的连接端点复核 PnP 状态。连接变化触发重新扫描，已断开连接的设备不能沿用左右耳缓存。被动接收器断连后需要新的电量包。插拔或恢复运行后重新核对接收器状态。
- 1.3 新增 SharedBoards.cs 与 WirelessKeys.cs，处理共用接收器、键盘型号码、唤醒满电复核和指定接口查询。LogitechLegacy.cs 仅在匹配的优联接口返回 1.x 标识时读取电池寄存器。MagicDevices.cs 通过指定的电量报告获取妙控设备状态。MoreMice.cs 提供额外的鼠标协议。
- MoreAudio.cs 与 ReceiverAudio.cs 处理 USB 音频设备和指定接收器。缺失百分比但已确认供电时，ScanResult.AddPower 独立记录状态。界面会隐藏进度条，最低电量模式优先选择带数字的设备。测试样本覆盖短回包、命令回显、断开、型号混用和档位估算等情况。
- HidTransport.cs 提供共享句柄、超时和可取消的重叠 I/O。StandardHid.cs 解析标准 Battery Strength。Logitech、Rongyuan、Razer、Asus、CompX、Extra、MoreKeys、Rapoo、Gamepads 和 Headsets 各负责相应来源。
- HidProfiles.cs 解析标识符、HID 描述符与声明的报告，提供可回放的通信流程。ExtendedScan.cs 负责选择查询方式、过滤、退避和缓存。MoreProfiles.cs 及 profiles\Brands 包含扩展型号。AtkSerial.cs 仅匹配 N9 Pro / Ultra 对应 USB 串口。PassiveScan.cs 仅对允许的状态接口使用共享只读句柄，保留解析后的电量。
- Bluetooth.cs 按设备容器合并已连接的蓝牙节点。BluetoothExtras.cs 读取标准 BLE 电池服务、兼容的已配对 RFCOMM 服务以及与设备地址相符的广播。profiles\Buds 和 BudsAdvert.cs 处理分耳状态和充电盒。未返回的部位不补值。
- 新的品牌规则应核对已知 VID、PID、接口、报告 ID 和长度。仅监听上报的设备无需发送查询。不要向普通输入接口发送尝试性命令。遇到不一致的设备身份、命令回显、保留值或无效校验时应放弃读数。
- 已适配的型号并未逐台验证。请参阅“使用说明.txt”与“第三方说明.txt”。改编的协议文件和测试均保留来源说明，授权文件在 Licenses 中。

## 许可说明

第三方许可及署名见 Licenses 与第三方说明。仓库没有额外声明 PeriGlance 原创部分的开源许可，请勿将第三方许可误当成整个项目许可。
