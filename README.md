# 桌面助手 (DesktopAssistant)

一款轻量级的 Windows 桌面整理工具，帮助您高效管理桌面图标和文件。

## 功能特性

### 🗂️ 收纳区管理
- **智能分类**：自动将桌面文件按类型分类到不同收纳区
  - 文件夹：存放文件夹
  - 文档：存放文档文件（doc、pdf、txt 等）
  - 应用程序：存放程序和快捷方式
  - 最近使用：记录最近打开的文件
- **自定义收纳区**：可创建新的收纳区，手动添加文件
- **磁吸对齐**：收纳区之间自动磁吸对齐，保持整齐布局
- **两种视图模式**：列表视图和图标视图，一键切换

### ✅ 待办事项
- **今日待办**：在屏幕右下角显示待办事项挂件
- **快速添加**：输入待办内容，一键添加
- **完成标记**：勾选完成，自动保存

### 🎨 界面定制
- **主题切换**：日间模式、夜间模式、自动模式
- **透明度调节**：收纳区和待办挂件透明度可调
- **macOS 风格**：现代化界面设计，圆角卡片、侧边栏导航

### ⚙️ 系统功能
- **隐藏桌面图标**：一键隐藏桌面原生图标，只显示收纳区
- **开机自启**：支持开机自动启动
- **全局热键**：Win+Shift+D 快速显示/隐藏收纳区
- **数据导入导出**：备份和恢复配置数据

## 安装使用

### 运行要求
- Windows 10/11
- .NET 8.0 Runtime

### 启动方式
1. 双击 `DesktopAssistant.exe` 启动
2. 或使用 `run.ps1`  PowerShell 脚本启动

### 快捷操作
- **托盘图标**：右键点击托盘图标可快速操作
- **双击托盘**：显示所有窗口
- **Win+Shift+D**：全局热键切换显示

## 项目结构

```
DesktopAssistant/
├── App.xaml              # 应用入口和全局资源
├── App.xaml.cs           # 应用逻辑
├── Views/
│   ├── FenceWindow.xaml      # 收纳区窗口
│   ├── FenceWindow.xaml.cs   # 收纳区逻辑
│   ├── TodoWidget.xaml       # 待办挂件
│   ├── TodoWidget.xaml.cs    # 待办逻辑
│   ├── SettingsWindow.xaml   # 设置窗口
│   └── SettingsWindow.xaml.cs # 设置逻辑
├── ViewModels/
│   └── MainViewModel.cs      # 主视图模型
├── Models/
│   ├── AppData.cs            # 应用数据模型
│   ├── Fence.cs              # 收纳区模型
│   ├── FenceRule.cs          # 收纳规则模型
│   └── TodoItem.cs           # 待办项模型
├── Services/
│   ├── StorageService.cs     # 数据存储服务
│   ├── FenceService.cs       # 收纳区服务
│   ├── FileIconService.cs    # 文件图标服务
│   ├── DesktopIconService.cs # 桌面图标服务
│   ├── AutoStartService.cs   # 自启动服务
│   └── LogService.cs         # 日志服务
├── Helpers/
│   ├── Converters.cs         # 数据转换器
│   ├── MagnetSnap.cs         # 磁吸对齐算法
│   ├── RelayCommand.cs       # 命令实现
│   └── ViewModelBase.cs      # ViewModel 基类
└── data/
    └── appdata.json          # 用户数据文件
```

## 技术栈

- **.NET 8.0** - 运行框架
- **WPF** - 用户界面框架
- **MVVM** - 架构模式
- **System.Text.Json** - 数据序列化
- **Hardcodet.NotifyIcon.Wpf** - 系统托盘图标

## 配置文件

用户数据存储在 `data/appdata.json`，包含：
- 收纳区配置（位置、大小、文件列表）
- 待办事项列表
- 主题设置
- 透明度设置
- 最近使用文件记录

## 联系开发者

- 📧 邮箱：1069917206@qq.com
- 💬 微信：weiyien

如有问题或建议，欢迎联系反馈。

## 版本历史

### v1.0.0
- 初始版本发布
- 收纳区智能分类功能
- 待办事项管理
- 主题切换（日间/夜间/自动）
- macOS 风格界面设计
- 隐藏桌面图标功能
- 全局热键支持

---

Copyright © 2025 DesktopAssistant