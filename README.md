# PROE2001_L_Win11 — Pro/ENGINEER 2001 (2001280) Windows 10/11 原生硬件 OpenGL 加速与兼容层

> **署名**：`LHL`  
> **项目主页**：https://github.com/lhl1/PROE2001_L_Win11  
> **适用版本**：Pro/ENGINEER 2001（Release 23.0 Build `2001280`，32 位 x86）  
> **运行环境**：Windows 10 / Windows 11 x64（支持单屏 / 多屏 / 4K 高分屏与现代 NVIDIA / AMD / Intel 显卡）

> **版权与合规声明**：本仓库**仅包含**自主编写的 Windows 10/11 兼容启动器、32 位零 CRT OpenGL 加速代理层、默认快捷键配置 `config.pro`、构建与验证脚本及技术文档，**不包含任何 PTC 原版程序文件（`xtop.exe`、`nmsd.exe` 等）、授权文件（`license.dat`）或用户三维模型**。使用者需自备合法授权的 Pro/ENGINEER 2001（`2001280`）安装目录。

---

## 一、项目亮点与实测性能飞跃

Pro/ENGINEER 2001 是一款诞生于 2001 年的精密工业 CAD 软件，在现代 Windows 10/11（尤其是多显示器 + DWM 合成器 + 现代显卡驱动）环境下，打开高面数 STL / 大型装配体时会出现严重卡顿（约 1.3 FPS）。

本项目在**零修改磁盘原版 `xtop.exe`（`Win10/core.sha256` 189 个核心文件 100% 原始一致）**、**零减面/零改动几何精度**的前提下，参考现代 **Creo 9.0.2.0** 的 GPU 保留模式（Retained-Mode VRAM 驻留）架构，通过仅 **91 KB** 的 32 位原生 OpenGL 兼容层（`i486_nt/obj/opengl32.dll`），实现了跨越式图形加速：

### 双屏 `01.stl`（858,415 三角面，1,289,020 条边）四阶段实测对比

> 测试环境：Windows 10 Pro x64 19045 | Intel i5-12400F | NVIDIA GeForce RTX 3050 6GB（驱动 610.47）| 双屏（3840×2160 + 1920×1080）

| 指标（3 轮中位数 / Trace 实测） | 原版双屏基线 (`WIN32_GDI`) | Stage 1–2（硬件 OpenGL + DWM 刷新合并） | Stage 3（GL 1.2 + 线框合批） | **Stage 4C（GPU VBO 显存驻留）** | 相对基线提升 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 实际图形后端 | CPU `WIN32_GDI` | 100% RTX 3050 HW | 100% RTX 3050 HW | **100% RTX 3050 VBO** | — |
| 真实着色帧耗时 / 实时帧率 | ~788 ms (~1.3 FPS) | ~27 ms (~37 FPS) | 26.8 ms (~37.3 FPS) | **5.06–5.89 ms (~170–197 FPS)** | **~130×** |
| 滑块拖动中位帧间隔（24 步） | 788 ms | 31 ms | 31 ms | **14–15 ms** | **56.3×** |
| 动态旋转阶段 (`spin_phase`) | 11,866 ms | 1,413 ms | 1,440 ms | **1,131 ms**（渲染 3.7× 帧数） | **10.5×** |
| 点选高亮 (`select_to_clear`) | 6,131 ms | 275 ms | 264 ms | **265 ms** | **23.1×** |
| 取消高亮 (`clear_to_rep2`) | 7,288 ms | 322 ms | 326 ms | **354 ms** | **20.6×** |
| 首屏绘制 (`first_draw`) | 1,923 ms | 373 ms | 390 ms | **388 ms** | **5.0×** |
| `glFlush(FRONT)` 累计耗时 | 未优化 18,229 ms | 0.21 ms | 0.19 ms | **0.14–0.44 ms** | **~86,800×** |
| GPU VBO 缓存命中率 | — | — | — | **99.6%（547 命中 / 2 上传）** | 4.71 亿三角面仅耗时 **0.70 ms** |

---

## 二、核心技术概览（详细原理见技术文档）

完整反汇编地址、内存布局、跳板实现与排查历程请参阅 **[`docs/TECHNICAL_IMPLEMENTATION.md`](docs/TECHNICAL_IMPLEMENTATION.md)**。核心突破包括六大模块：

1. **多屏硬件 OpenGL 解锁（`SM_CMONITORS` IAT Hook）**：拦截 `USER32!GetSystemMetrics(80)` 与 `KERNEL32!GetProcAddress("GetSystemMetrics")`，绕过 `xtop.exe` 在 `0x457c30`/`0x45842a` 处的双屏硬编码熔断，无需拔线或改系统显示拓扑。
2. **软件单缓冲 PFD 升级硬件 ICD（`GDI32!SetPixelFormat` IAT Hook）**：修复 `0x458020` 强制要求 `PFD_SUPPORT_GDI` 导致 99.993% 绘制回退至 1996 年 CPU `Microsoft GDI Generic 1.1.0` 的问题，实现 `hw_begins = 3,868,638 / sw_begins = 0`。
3. **按上下文追踪的 DWM 前缓冲刷新合并**：将 `GL_FRONT` 下 386.7 万次零散 `glFlush()` 按 16 ms 周期合并，并在 `GetMessage`/`PeekMessage`/`SwapBuffers`/`glDrawBuffer`/`glClear`/`glLogicOp`/`glReadPixels`/`wglMakeCurrent` 前强制尾刷，零残影、零漏绘。
4. **修复 25 年历史级 `GL_VERSION` 解析缺陷（揭开“老 XP 更流畅”之谜）**：`xtop.exe`（`0x4585b7`/`0x5b1791`）仅识别 `"1.1"`/`"1.2"`，将现代驱动 `"4.6.0"` 误判为 OpenGL 1.0。返回 `"1.2.0 NVIDIA Compat"` 重新解锁 `0x45ACC0` 高速路径、`glPolygonOffset` 与硬件纹理对象。
5. **状态安全 `GL_LINE_STRIP -> GL_LINES` 顶点数组合批器 + 1 ms 多媒体时钟**：将 386.7 万次线框绘制合批为 1.06 万次 `glDrawArrays(GL_LINES)`，`glEnd` 耗时从 `80.57 ms` 降至 `0.12 ms`（提速 620×）。
6. **参考 Creo 9.0.2.0 的自适应 GPU VBO 显存驻留缓存（`0x45ACC0` 6 字节内存跳板）**：在运行时内存中（磁盘 `xtop.exe` 零改动）对 `0x45ACC0` 建立 11 字节安全跳板，将静态三角网格以 252 KB 静态分块流式上传至 GPU VRAM（**64 槽位 LRU**，按物理内存、显卡显存与剩余 32 位虚拟地址空间动态分配预算，32 GB RAM + 6 GB RTX 3050 自动分配 **1,024 MB**，并内置实时 32 位 VA 防溢出淘汰保护；支持 `PROE_GL_VRAM_MB` 手动覆盖至 2,048 MB）。
7. **4 GB 大地址空间超大模型适配（`Win10/BuildXtopLaa.ps1` -> `xtop_laa.exe`）**：针对 200 万面级超大 STL（如 `07.stl`，95.13 MB，1,995,058 三角面）突破原版 2 GB 虚拟内存上限崩溃（`Serious error - out of virtual memory`）的问题，在不改动原版 `xtop.exe` 的前提下生成独立副本 `i486_nt\obj\xtop_laa.exe`（仅翻转 PE 头 `0x116` 处 1 比特 `IMAGE_FILE_LARGE_ADDRESS_AWARE`，代码字节 0 改动），实测 199.5 万面 `07.stl` 正常打开、约 **82 FPS** 流畅渲染并无错保存 447.8 MB `.prt.1`。

---

## 三、快速安装与使用

### 1. 部署到你现有的 Pro/ENGINEER 2001（`2001280`）目录
1. 将本仓库中的以下文件复制到你的 Pro/ENGINEER 2001 根目录（建议先完整备份原目录）：
   - `ProE2001-Win10.exe`
   - `i486_nt\obj\opengl32.dll`
   - `configL\` 目录（含默认快捷键 `config.pro`、工具栏 `config.win.16`、颜色表 `color.map`、模型树 `tree.cfg`）
   - `Win10\` 目录
   - `使用说明.txt`
2. 如原版 `i486_nt\nms\nmsd.exe` 在 Win10/11 下启动即退，以及需启用 4 GB 大地址空间支持 200 万面级超大 STL，运行一次以下两条脚本（均基于你本地的原版文件生成独立副本，不改动原版核心）：
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\Win10\BuildNms.ps1
   powershell -NoProfile -ExecutionPolicy Bypass -File .\Win10\BuildXtopLaa.ps1
   ```
3. 直接双击根目录的 **`ProE2001-Win10.exe`** 启动即可。窗口标题栏将显示 `Pro/ENGINEER 2001 [LHL | github.com/lhl1/PROE2001_L_Win11]`。

### 2. 启动参数与环境变量控制

| 参数 / 环境变量 | 作用 |
| --- | --- |
| `ProE2001-Win10.exe` | 默认启用全部硬件加速与优化（双屏硬件 OpenGL + DWM 合并 + 线批 + GPU VBO） |
| `ProE2001-Win10.exe --stock-gl` | 一键透传回退至未启用图形优化的原版系统 OpenGL 路径 |
| `ProE2001-Win10.exe --no-laa` | 临时回退至原版 2 GB 地址空间 `xtop.exe` |
| `ProE2001-Win10.exe --gl-trace` | 输出详细 OpenGL 性能剖析日志至 `%LOCALAPPDATA%\ProE2001-W10\<会话>\gl_trace.log` |
| `ProE2001-Win10.exe --check` | 自动执行版本、装配、工程图与光栅转换自检 |
| `ProE2001-Win10.exe --display-check` | 自动执行带图形界面的样件打开/保存/退出回放自检 |
| `ProE2001-Win10.exe --about` | 查看软件署名（`LHL`）、项目主页与启用的优化特性 |
| `PROE_GL_VBO=0` | 单独关闭 Stage 4C GPU VBO 显存缓存 |
| `PROE_GL_VRAM_MB=<MB>` | 手动覆盖 VBO 显存上限（64–2048 MB；默认按物理内存与显存自动检测，32GB/6GB 下为 1024 MB） |
| `PROE_GL_BATCH=0` | 单独关闭 Stage 3 `GL_LINE_STRIP` 线框合批 |
| `PROE_GL_BACKEND=<路径>` | 预留接口：指定外部 32 位 Mesa3D（如 Zink / D3D12）`opengl32.dll` 作为底层后端 |

---

## 四、内置默认配置与快捷键（`\configL` 目录）

启动器默认从 **`\configL`** 目录自动加载全套配置（直接启动默认工作目录为 `\configL`，拖入其它模型/目录时通过进程级 `HOME` 自动继承）：
- **`configL\config.pro`**：`menu_translation both`（中英双语菜单）、便携公制模板路径（`$PRO_DIRECTORY\templates\mmns_asm_design.asm` / `mmns_part_solid.prt`）、`pro_colormap_path $PRO_DIRECTORY\configL`、`mdl_tree_cfg_file $PRO_DIRECTORY\configL\tree.cfg`、`spin_with_part_entities yes`、`flip_arrow_scale 2`、`save_model_display shading_med`、`step_appearance_layers_groups yes`、`max_animation_time 0`。
- **`configL\config.win.16` / `color.map` / `se.map` / `tree.cfg`**：自定义工具栏布局、颜色外观表与模型树列配置。
- **常用 `mapkey` 快捷键**：`` ` ``（草绘视图）、`F1`（草绘参照）、`F4`（基准显示切换）、`F5`（创建特征）、`F6`（测量距离）、`F7`（全局干涉）、`F8`（拔模检查）、`1`（偏置曲面）、`2`（外观曲面着色）、`3`（外观管理器）、`z`（图层）、`e`（拉伸）、`q`（切口）、`r`（倒圆角）、`t`（倒角）、`g`（拔模）、`a`（替换）、`w`（复制曲面）、`s`（边界混合）、`f`（合并曲面）、`d`（实体化）、`v`（变换曲面）、`b`（修剪曲面）、`h`（自由曲面）、`y`（延伸曲面）、`u`（偏置实体面）、`i`（复合近似曲线）、`k`（对称约束）、`l`（中心线）。

---

## 五、从源码重新构建

依赖环境：Windows 10/11 + `.NET Framework 4.0`（系统自带 `csc.exe`）+ 32 位支持版 MinGW-w64（默认路径 `D:\Qt\Tools\mingw1310_64\bin`，可在 `Win10\glcompat\BuildGlCompat.ps1` 中修改 `$mingwBin`）。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Win10\Build.ps1
```

构建产物：
- `i486_nt\obj\opengl32.dll`（约 91 KB，`-m32 -nostdlib`，仅依赖系统 `KERNEL32.dll` 与 `GDI32.dll`，导出全部 368 个系统 `opengl32.dll` 符号）
- `ProE2001-Win10.exe`（约 23 KB，x86 WinForms 启动器）

---

## 六、工业精度与完整性验收

- **核心文件完整性**：`Win10\core.sha256` 全部 189 个原版文件（含 `xtop.exe`）SHA-256 校验 **0 改动**。
- **几何精度回归**：`Win10\Verify\VerifyGeometry.exe` 对 9 个零件 + 2 套装配执行原版 J-Link `Inspect.class` 质量属性/特征/再生验证，与 `baseline.txt` 散列 100% 一致。
- **高密度 STL 保存复核**：优化版保存的 `01.prt.1` 经原版 J-Link 核验，摘要 SHA-256 与基线完全一致（2 特征、0 失败）。
- **视觉 A/B 验收**：`01.stl` 着色/高亮/重画与参数化实体 `exercise1_1.prt` 逐帧核对，光照、法线、颜色与原版完全一致，无残影、无破面。

---

## 七、目录结构

```text
PROE2001_L_Win11/
├── README.md                          # 项目说明（本文件）
├── docs/
│   └── TECHNICAL_IMPLEMENTATION.md    # 完整逆向分析与分阶段技术实现详解
├── 使用说明.txt                        # 终端用户中文使用说明
├── configL/                           # 默认配置目录（快捷键/工具栏/颜色/模型树）
│   ├── config.pro                     # 默认快捷键 mapkey 与配置
│   ├── config.win.16                  # 自定义工具栏布局
│   ├── color.map / se.map             # 自定义外观颜色表
│   └── tree.cfg                       # 自定义模型树列配置
├── ProE2001-Win10.exe                 # 预编译启动器（LHL）
├── i486_nt/obj/
│   └── opengl32.dll                   # 预编译 32 位零 CRT OpenGL 加速层（LHL）
└── Win10/
    ├── Launcher.cs                    # 启动器核心（环境隔离、核验、名称服务管理）
    ├── Run.cs                         # 会话调度、自检与命令行入口
    ├── Build.ps1                      # 一键全量构建脚本
    ├── BuildNms.ps1                   # 本地生成兼容名称服务脚本
    ├── core.sha256                    # 189 个原版核心文件 SHA-256 校验清单
    ├── glcompat/
    │   ├── opengl32_compat.c          # OpenGL 代理、IAT Hook、线批、GPU VBO 缓存源码
    │   └── BuildGlCompat.ps1          # 32 位零 CRT 代理 DLL 构建脚本
    ├── Verify/                        # J-Link 工业几何精度验证源码与基准
    └── 验证记录/                       # 性能优化报告、兼容说明、几何与文件核对记录
```
