# 开源异地联机实施计划
Goal: 没有自有服务器时使用开源EasyTier完成真实房间邀请与游戏TCP转发。
Architecture: PeerRoomInvite/PeerRoomSession 独立模型与进程生命周期；PeerRoomView 负责创建加入UI，复用现有环境匹配、模组清单和游戏启动。EasyTier作为独立许可组件。
Spec: docs/superpowers/specs/2026-11-24-peer-multiplayer-design.md
- [x] 先写PeerChecks：邀请校验、过期/错误拒绝、无密钥日志、受限参数，真实双节点转发/停止；实现模型和组件进程。
- [x] 接通UI：创建房间、自动发现本机端口、复制邀请、粘贴加入、环境匹配/独立准备、显示真实状态/停止、公共节点设置。
- [x] 回归：局域网检查、UI各分辨率、真实进程双节点和公共节点连通；修复实际失败。
- [x] 许可与发布：组件来源/校验/源码/许可，自包含目录与ZIP，桌面快捷方式；明确异地验收边界。

完成记录（2026-11-25）：EasyTier 最终自编译版本通过本机及真实公共节点发现/清单/TCP检查；限制端口检查通过；邀请校验/脱敏通过。真实WPF建房/生成邀请/导航保持/停止清理及84项布局通过，LanChecks原联机回归通过。独立审查端口互异问题已修复并回归。自包含发布与PE/源码/许可校验通过。
构建调整：Windows10+静态CRT，去掉Win7thunk；保留smoltcp/socks5（端口转发所需）/AES-GCM/websocket。修改pnet原始抓包入口及Npcap接口筛选，源码与补丁入分发包，无Npcap文件。
验收边界：同机双进程通过公共节点发现/真实TCP，不冒充两台不同网络的Minecraft客户端验收。
