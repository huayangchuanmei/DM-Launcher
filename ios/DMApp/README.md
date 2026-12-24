# DMApp

此目录包含 SwiftUI 界面与业务逻辑。完整游戏入口由 `../RuntimeHost/` 集成。

在 Mac 上可执行 `bash run-simulator.sh` 编译并启动独立界面开发版。它不包含原生游戏宿主，不能用于验证游戏运行。设置 `DM_DEVICE` 可指定模拟器。

`build-device.sh` 仅编译未签名的界面开发版。完整宿主构建请参阅 [上级 README](../README.md)。
