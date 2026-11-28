# Java自动管理页首轮

依据已确认38号设计，继续WPF现有结构。此步只还原自动管理页与本页实例选择预览，不扫描或运行Java、不下载、不写配置。手动指定39号页留后续。

1. VisualChecks增加JavaManagement/JavaManagementEmpty/JavaManagementLongName场景，检查真实实例选择、无假检测、自动开关预览与返回入口。
2. 新增JavaManagementView.cs，MainWindow分发设置/Java；读取现有实例列表，选择仅本页有效，不改变默认实例。
3. 自动管理开关只预览；缺实例显示引导，运行要求/本地环境显示未检测；扫描、添加、检查与手动指定在未接入时禁用。
4. 运行布局检查和Release构建，人工查看原生渲染；生成内置图片对照，更新逐页状态与进度。
