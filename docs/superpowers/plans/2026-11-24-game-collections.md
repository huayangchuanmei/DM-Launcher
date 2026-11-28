# 游戏合集与收藏实施计划

Goal: 完成侧栏合集与游戏改名收藏。
Architecture: InstanceLibrary 兼容持久化；InstanceCollectionsView 集中侧栏、菜单、编辑页；HomeView 复用标记。
Tech Stack: WPF / .NET 9。
Spec: docs/superpowers/specs/2026-11-24-game-collections-design.md

- [x] 数据：先写 CollectionChecks 覆盖旧JSON、合集CRUD、移动、收藏、重命名、重读、扫描保留与删除不动文件；验证失败，再实现。
- [x] 界面：可搜索/折叠的合集侧栏，菜单操作和编辑页，命名图标库；保留实例自动化ID与选择逻辑。
- [x] 验证：数据检查、真实UI编辑保存/取消/收藏移动、300项滚动与68项布局。复核安全的目录与旧数据兼容。
- [x] 发布：独立自包含目录/ZIP、说明、更新桌面快捷方式。保留旧发布与真实实例文件。

追加用户要求：命名实例资源页为空。已证实真实元数据 clientVersion=1.20.1，而旧实例 Version=1.20.1玩游戏；统一解析导入/扫描/旧列表及资源入口。真实WPF自动查询40项验证通过。

完成记录：CollectionChecks、InstanceChecks、ResourceChecks、CompletionUiChecks（含真实扫描和网络资源查询）通过；新页面截图已目视检查。独立审查无重要缺陷。发布自包含目录并打包。
