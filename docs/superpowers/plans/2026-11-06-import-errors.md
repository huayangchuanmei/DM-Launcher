# 导入识别与目标冲突首轮

按51/52号设计接只读检查。ZIP只读根manifest.json/modrinth.index.json，限制清单1MiB和JSON深度，重复/歧义清单不通过；找到JSON不等于验证包协议或可安装。不解压、不联网、不建实例。目标仅检查存在/空目录/源目标重叠，不测试写权限；建议新路径不创建。复制导入始终禁用。

先ImportChecks验证缺清单/坏ZIP/坏JSON/超限/重复/可读JSON/文件不变、目录冲突/空/缺失无创建；再实现ImportInspection.cs。VisualChecks验证51/52真实临时只读结果、禁用安装/返回及布局。新增PackImportView.cs，ShowImport整合包入口接通。回归构建/对照并更新51/52。
