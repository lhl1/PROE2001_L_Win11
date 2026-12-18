# Pro/ENGINEER 2001（2001280）Windows 10/11 兼容性与现代 OpenGL GPU 加速完整技术实现文档

> **署名**：`LHL`  
> **项目主页**：https://github.com/lhl1/PROE2001_L_Win11  
> **文档日期**：2026-12-18

本文完整记录将 2001 年发布的 32 位精密工业 CAD 软件 **Pro/ENGINEER 2001（Release 23.0 Build 2001280）** 在现代 Windows 10/11 x64（多屏、DWM 合成器、NVIDIA RTX 3050 驱动 610.47）上实现**零改动磁盘核心、零精度损失、85.8 万面 STL 拖动帧率从 1.3 FPS 提升至 ~170 FPS（~130×）**的全套逆向分析、架构设计、代码实现与工业级验证过程。

---

## 第一章：项目原则与 Windows 10/11 兼容启动层设计

### 1.1 工业软件硬性约束
1. **磁盘原版零篡改**：`i486_nt\obj\xtop.exe` 及 `Win10\core.sha256` 中的 189 个原版核心文件在磁盘上保持 100% 原始字节不变，每次启动前由 `Launcher.CheckFiles()` 强制校验 SHA-256。
2. **零几何精度妥协**：严禁对模型做减面、焊点、简化或强开 `lods_enabled yes` / `frames_per_sec yes`（实测对 85.8 万面 STL 强开 LOD 会触发原版 `XAR_PRE_RELOC: too big array` 崩溃，退出码 3）。
3. **零系统环境污染**：不修改全局 Windows 注册表、不修改系统环境变量、不修改 NVIDIA 控制面板全局配置、不更改用户物理多屏拓扑。
4. **一键回退能力**：通过 `--stock-gl` 或环境变量 `PROE_GL_COMPAT=0` / `PROE_GL_VBO=0` 可随时无损回退至原版行为。

### 1.2 Windows 10/11 兼容启动器（`Win10/Launcher.cs` + `Win10/Run.cs`）
- **授权与路径隔离**：原版 `bin\proe2001.bat` 将 `LM_LICENSE_FILE` 硬编码至 `C:\PROE2001\license.dat`；启动器在当前进程环境中动态绑定同目录 `license.dat`，并通过 `ptc_startup.bat`（原版批处理官方支持的钩子）切换工作目录，不污染原目录。
- **非管理员目录助手回退**：在普通用户权限下 `i486_nt_ptc_setvars.exe` 可能无法遍历父目录导致 `PRODIR` 为空；启动器先尝试原版助手，失败时仅在会话临时目录生成带 `PRODIR` 修正的批处理副本。
- **名称服务 `nmsd.exe` 超时修复（`Win10/BuildNms.ps1`）**：原版 `i486_nt\nms\nmsd.exe` 在现代 Windows 上因旧 32 位等待参数溢出导致启动即退；`BuildNms.ps1` 校验原版 `nmsd.exe` SHA-256（`97A0770B...`）与偏移 `0xE51F` 处指令字节（`68 00 00 00 40`）后，在独立副本 `Win10\nmsd_2001280.exe` 中仅将偏移 `0xE520` 的 4 字节等待参数修改为 `604800` 秒（7 天），并用临时端口 + 原版 `nmsq.exe -ping` 验活、退出时优雅 `-shutdown`。
- **光栅图像工具兼容**：原版 `convert_image.exe` 为 IA-64（Itanium，`0x0200`）架构无法在 x64 Windows 上运行；启动器仅将 `PRO_IMAGE_CONVERTER` 指向本机已验证 SHA-256 的 Creo 9 x64 `convert_image.exe`（纯光栅 BMP/TIFF 转换，不涉及任何 CAD 几何计算）。

---

## 第二章：性能卡顿根因的深度逆向与剖析

使用自研测试框架对双屏环境下 `01.stl`（42,920,834 字节，858,415 三角面，1,289,020 条边，2,795 条开放边界边）进行自动化基准测试，并对 `xtop.exe` 进行反汇编与实时 OpenGL 调用剖析，逐层挖出 **5 大历史级性能根因**：

### 根因 1：双屏硬编码 OpenGL 熔断（强制降级为 1.3 FPS CPU `WIN32_GDI`）
- 反汇编 `xtop.exe` 发现：OpenGL 初始化函数 `ogl_init`（`0x457c30 -> 0x457c40`）调用 `0x434df0 -> 0x700053(0x50)`（其中 `0x50 = 80 = SM_CMONITORS`）。
- `0x700053` 通过 `InitMultipleMonitorStubs`（`0x6fff7b`）动态调用 `GetProcAddress(USER32.dll, "GetSystemMetrics")`。
- 当检测到显示器数量 `> 1` 时，程序直接跳转至 `0x45842a` 返回失败，调用方 `0x45507f` 强制切回 CPU 软件后端 `WIN32_GDI`——即使在 `config.pro` 中写死 `graphics opengl` 或命令行传 `-g:opengl` 也完全无效。

### 根因 2：单缓冲像素格式强制要求 `PFD_SUPPORT_GDI`（99.993% 绘制走 1996 年 CPU 软件光栅化）
- 解锁双屏 OpenGL 后，实时剖析日志显示一个惊人现象：`sw_begins = 3,867,475` vs `hw_begins = 288`——超过 99.993% 的几何绘制仍然在 CPU 上软件光栅化！
- 反汇编 `0x458020` 发现：Pro/E 2001 枚举单缓冲 `PIXELFORMATDESCRIPTOR` 时硬性要求 `PFD_SUPPORT_GDI (0x10)` 标志。在 Windows 10/11 的 WDDM 现代驱动（NVIDIA RTX 3050）下，硬件 ICD 像素格式不再同时携带 `PFD_SUPPORT_GDI`，导致 `ChoosePixelFormat` 回退到 PFD #181 / #188（`Microsoft GDI Generic 1.1.0` CPU 软件渲染器）。

### 根因 3：`GL_FRONT` 前缓冲每图元 `glFlush()` 风暴阻塞 Windows 10/11 DWM 合成器
- `xtop.exe` 在 `0x45bf58`（`SwapBuffers` 之后）习惯性切回 `glDrawBuffer(GL_FRONT)`，随后在 41 处图元绘制函数末尾逐条调用 `glFlush()`。
- 在 Windows XP 时代（无常驻桌面合成器）直接写前缓冲开销极低；但在 Windows 10/11 常驻 DWM 合成器架构下，每次 `GL_FRONT` `glFlush()` 都会触发跨进程桌面合成同步。
- 实测单次会话调用 `glFlush(FRONT)` 高达 **3,867,163 次**，仅 `glFlush` 自身阻塞耗时就达 **18,229 ms（18.23 秒）**！

### 根因 4：揭开“老 Windows XP 电脑反而更快”的 25 年历史级 Bug（`GL_VERSION` 字符串解析缺陷）
- 反汇编 `0x4585b7`、`0x5b1791`、`0x455620`、`0x455e1f` 发现：Pro/E 2001 解析 `glGetString(GL_VERSION)` 时仅识别 `"1.1"` 和 `"1.2"` 开头。
- 现代 RTX 3050 返回 `"4.6.0 NVIDIA 610.47"`，被 `xtop.exe` 误判为 **1992 年的 OpenGL 1.0**！
- 后果：直接禁用 OpenGL 1.2 顶点数组路径（`0x45acc0` 退化为纯立即模式 `0x45a740`）、禁用 `glPolygonOffset` 与硬件纹理对象。而老 Windows XP 驱动恰巧报告 OpenGL 1.2 或导出 `GL_EXT_vertex_array`，因而自动走上了高速路径！

### 根因 5：立即模式 CPU 顶点提交瓶颈（`0x45ACC0` 与 `GL_LINE_STRIP` 风暴）
- 解决前 4 个问题后，OpenGL 驱动自身总开销已压低至 **5.14 ms**，但 85.8 万面 `01.stl` 的真实着色帧率停留在 **37.1 FPS（27.0 ms/帧）**。
- 通过在代理 DLL 的 `hook_glBegin(GL_TRIANGLES)` 中记录 `__builtin_return_address(0)`，精确定位出全部 156 次整模着色调用均来自同一指令地址 `0x0045AE21`——即 `xtop.exe` 的 **`DrawMesh` (`0x45ACC0`)**：每旋转一帧，CPU 都要执行 858,415 次循环，逐个调用 `glNormal3fv` + 3× `glVertex3fv`（每帧 257.5 万顶点，整次会话 4.09 亿次顶点提交！）。
- 同时，选中/取消高亮线框会发出 **3,867,127 次** `glBegin(GL_LINE_STRIP)` 小批次调用。

---

## 第三章：零 CRT 32 位 `opengl32.dll` 代理层构建架构

为确保兼容层体积最小、零外部运行库依赖（不依赖 `libgcc_s_dw2-1.dll` / `libwinpthread-1.dll` / VC++ Runtime）且不与原版进程 CRT 冲突：

- **自动全量符号导出（`Win10/glcompat/BuildGlCompat.ps1`）**：
  1. 解析本机 `C:\Windows\SysWOW64\opengl32.dll` 全部 **368 个导出符号与序号**。
  2. 为未 Hook 的函数生成纯 x86 汇编跳转桩（`gl_thunks.S`），首次调用惰性解析真实函数指针，后续直接 `jmp *%eax`，零栈帧开销。
  3. 使用 `dlltool -m i386 -f --32` 生成最小 32 位 `KERNEL32.dll` / `GDI32.dll` 导入库。
  4. 使用 `gcc -m32 -O2 -fno-stack-protector -mno-stack-arg-probe -nostdlib` 编译并用 `ld -m i386pe --shared -e _DllMain@12` 链接。
  5. 最终产物 `i486_nt\obj\opengl32.dll` 仅 **91,136 字节**，`objdump -p` 验证仅依赖系统自带的 `KERNEL32.dll` 和 `GDI32.dll`。
- **绝不在 `DllMain` 中调用 `LoadLibraryA`**：遵循 Windows Loader Lock 规范，真实 `SysWOW64\opengl32.dll` 在首个 OpenGL 函数调用时由临界区保护惰性加载；同时预留 `PROE_GL_BACKEND` 环境变量，支持挂载任意外部 32 位 OpenGL/Mesa3D 后端。

---

## 第四章：分阶段核心优化实现详解

### 4.1 Stage 1–2：双屏解锁 + 硬件 ICD PFD 升级 + DWM 刷新合并
1. **双屏解锁**：IAT 拦截 `USER32.dll!GetSystemMetrics` 与 `KERNEL32.dll!GetProcAddress`，当 `nIndex == 80 (SM_CMONITORS)` 时仅对本进程返回 `1`。
2. **硬件 ICD PFD 升级**：IAT 拦截 `GDI32.dll!SetPixelFormat`，当检测到请求像素格式带有 `PFD_GENERIC_FORMAT` 且非 `PFD_GENERIC_ACCELERATED` 时，遍历设备所有硬件 ICD 格式，按相同单/双缓冲属性、颜色位数、深度位数、模板位数及 `PFD_SWAP_COPY` 评分选出最优 RTX 3050 硬件格式（如 PFD #3 / #108）替换。
3. **按 `HGLRC` 追踪的 DWM 前缓冲刷新合并**：
   - 维护最多 32 个 `HGLRC` 的独立 `draw_buf` 状态（区分单缓冲默认 `GL_FRONT` 与双缓冲默认 `GL_BACK`）。
   - 在 `GL_FRONT` 模式下，`glFlush()` 按 `16 ms` 周期合并，置位 `g_front_dirty = 1`；在 `GL_BACK` 模式下忽略冗余 `glFlush()`。
   - 在 `SwapBuffers`、`glDrawBuffer` 切换、`glFinish`、`glReadPixels`、`glClear`、`glLogicOp`、`wglMakeCurrent`、`wglDeleteContext` 以及消息循环 `GetMessageA/W`、`PeekMessageA/W` 入口处调用 `flush_front_if_dirty()` 强制尾刷，确保交互停止时最后一帧 100% 立即呈现，零残影。
4. **解除双重垂直同步**：在 `wglMakeCurrent` 中调用 `wglSwapIntervalEXT(0)`，避免与 Windows 10/11 DWM 合成器叠加等待。

### 4.2 Stage 3：`GL_VERSION 1.2` 修复 + 状态安全线框合批器 + 1 ms 时钟
1. **`GL_VERSION` 兼容报告**：`hook_glGetString(GL_VERSION)` 在启用 `PROE_GL_VER12=1` 时返回 `"1.2.0 NVIDIA Compat"`，精准恢复 Pro/E 2001 原生 OpenGL 1.2 功能集。
2. **状态安全 `GL_LINE_STRIP -> GL_LINES` 合批器**：
   - 在 `hook_glBegin(GL_LINE_STRIP)`（且 `!g_in_list`）时拦截顶点流，将连续折线拆分为线段对写入静态 65,536 顶点缓冲区 `g_line_buf`（零堆分配）。
   - 在 25+ 个状态切换 API（`glColor*`、`glLineWidth`、`glLineStipple`、`glEnable`/`glDisable`、所有矩阵/视口/裁剪/属性栈调用、`glDrawBuffer`、`glFlush`、`glCallList` 等）及缓冲满时自动通过 `glPushClientAttrib` + `glVertexPointer` + `glDrawArrays(GL_LINES)` + `glPopClientAttrib` 提交。
   - 实测将 `3,867,127` 次 `glBegin(GL_LINE_STRIP)` 合并为 `10,615` 次 `glDrawArrays(GL_LINES)`，`glEnd` 累计耗时从 `80.57 ms` 降至 `0.12 ms`。
3. **1 ms 多媒体时钟**：惰性加载 `winmm.dll` 调用 `timeBeginPeriod(1)`（`DLL_PROCESS_DETACH` 时调用 `timeEndPeriod(1)` 释放），消除 Windows 默认 15.6 ms 时钟量化抖动。

### 4.3 Stage 4C：参考 Creo 9.0.2.0 的 GPU VBO 显存驻留缓存（突破性 170 FPS）
调研官方 2024 年 **Creo 9.0.2.0**（`x86e_win64\obj\xtop.exe` 与 `pgltoolkit_sh.dll`）发现：尽管其 64 位 `MtPglDB` 场景图无法直接链接到 32 位 Pro/E 2001，但其最核心的渲染代差正是 **GPU 显存保留模式（Retained-Mode VBO Caching）**——几何体仅上传 GPU 显存一次，旋转/平移/缩放时 CPU 只需更新模型视图矩阵并执行单次 `glDrawArrays`。

#### 关键难点与突破
1. **为何修改全局虚表未命中**：最初修改全局驱动虚表 `*(void***)0x44ddd58` / `0x44ddd60` 的 `+0x2b0` 槽位虽成功写入，但 `Hook_DrawMesh` 调用计数仍为 0；通过 `hook_glBegin(GL_TRIANGLES)` 打印 `__builtin_return_address(0)`，得到 `TriCallers: 0x0045AE21=156`，证实 `xtop.exe` 在窗口创建早期已将虚表指针拷贝至私有结构。
2. **6 字节无损内存跳板（Trampoline Detour）**：
   - 反汇编 `0x45ACC0` 入口序言为完全位置无关的 6 字节指令：
     ```asm
     45acc0: 55              push   %ebp
     45acc1: 8b ec           mov    %esp, %ebp
     45acc3: 83 ec 18        sub    $0x18, %esp
     45acc6: 8b 45 08        mov    0x8(%ebp), %eax   ; 精确指令边界
     ```
   - 安装前严格校验 `0x45ACC0`（`0x83EC8B55`）、`0x45ACC4`（`0x18EC`）与 `0x45AE16`（`0x3C8D046A`）三处 Build `2001280` 特征字节，仅在 `PROE_GL_OPT=1 && PROE_GL_VBO!=0` 时在进程 RAM 中安装 11 字节 `VirtualAlloc` 跳板（`55 8B EC 83 EC 18 E9 <rel32 to 0x45ACC6>`）并在 `0x45ACC0` 写入 `E9 <rel32 to Hook_DrawMesh> 90` + `FlushInstructionCache`。磁盘上的 `xtop.exe` 保持 100% 原始字节。
3. **零 32 位堆分配的流式 VBO 缓存设计**：
   - 精确复刻 `0x45ACE3..0x45AD16` 的纹理模式判定条件，仅缓存非条带、非纹理的大三角网格（`num_tris >= 128`），其余无缝走原函数跳板。
   - **数据结构**：32 槽位按 `HGLRC` 隔离的 LRU 缓存表，显存硬上限 `256 MB`；使用静态 252 KB 缓冲 `g_vbo_chunk[3500 * 18]` 分块重排为与 `0x45AE48`/`0x45AE9C` 100% 一致的 `(v0, v2, v1)` 绕序与平面/平滑交错法线（步长 24 字节：`float3 pos + float3 normal`），通过 `glBufferSubData` 流式上传至 GPU VRAM——**完全不占用宝贵的 32 位虚拟地址空间堆内存**。
   - **自动失效机制**：每次绘制前以 64 位 FNV-1a 对源顶点数组执行 32 点均匀采样 + 首尾校验，任何几何修改/再生立即触发重新上传；上下文销毁（`wglDeleteContext`）或超限时自动 `glDeleteBuffers` 释放显存。
4. **实测效果**：
   - `01.stl`（858,415 面 = 58.9 MB VBO）首次上传耗时仅 **~11–22 ms**；
   - 后续每帧旋转/拖动仅 1 次 `glDrawArrays(GL_TRIANGLES, 0, 2575245)`，**547 次缓存命中绘制 4.71 亿个三角面，CPU 侧累计仅耗时 `0.70 ms`**（0.0013 ms/次）！
   - 平均着色帧耗时从 `26.8 ms`（37.3 FPS）暴降至 **`5.06–5.89 ms`（~170–197 FPS）**。

---

## 第五章：默认快捷键集成与软件署名实现

1. **默认配置目录 `\configL`**：
   - 统一存放于 `\configL` 目录（`config.pro`、`config.win.16`、`color.map`、`se.map`、`tree.cfg`）。启动器 `Win10/Launcher.cs` 与 `Win10/Run.cs` 在正常启动时默认将其设为工作目录与进程级 `HOME`（测试模式 `--check`/`--display-check`/`VerifyGeometry` 仍保持隔离）。
   - `configL\config.pro` 采用纯 ASCII 无 BOM + CRLF 格式，完整保留全部 `mapkey` 定义顺序，并将模板路径、颜色表与模型树配置统一绑定至 `$PRO_DIRECTORY\templates\...` 与 `$PRO_DIRECTORY\configL`。
2. **软件署名与网址植入（`LHL` | `https://github.com/lhl1/PROE2001_L_Win11`）**：
   - **主窗口标题栏**：在 `opengl32_compat.c` 中通过 IAT 拦截 `USER32.dll!SetWindowTextA/W`，当标题包含 `"Pro/ENGINEER 2001"` 且尚未含 `"LHL"` 时自动追加 `" [LHL | github.com/lhl1/PROE2001_L_Win11]"`（纯栈缓冲、零 CRT、不改磁盘 `xtop.exe`）。
   - **PE 版本元数据与启动器界面**：在 `Win10/Launcher.cs` 写入 `AssemblyCompany` / `AssemblyProduct` / `AssemblyCopyright` / `AssemblyDescription`，在 `Win10/Run.cs` 启动日志、错误提示框与 `--about` 信息框中展示署名与项目主页。

---

## 第六章：工业级精度与视觉全量验收记录

1. **视觉 A/B 实证（解释高密度 STL 选中纯红 / 取消选中品红+黄边现象）**：
   - 经 `STOCK`（未优化原版 `WIN32_GDI`）、`HW_NOOPT`（仅解锁硬件 OpenGL）、`OPT`（全优化）三组对比截图证实：对 85.8 万面 STL 面组（Quilt），原版点选即会用 1px 红色高亮绘制全部 1,289,020 条边线（视觉呈整件鲜红），取消选中未重画前会用面组默认色（品红内部边 + 黄色 2,795 条开放边）覆盖视口，按 `Ctrl+R` 重画或拖动旋转即恢复灰色着色；常规参数化实体 `exercise1_1.prt` 在 `STOCK` 与 `OPT` 下逐像素一致。
2. **全量自动化验收清单（全部 PASS）**：
   - `ProE2001-Win10.exe --check`：退出码 `0`（版本 `2001280`、`exercise1.asm`、`a4_drawing.drw`、BMP→TIFF 384 像素全一致）。
   - `ProE2001-Win10.exe --display-check`：退出码 `0`。
   - `Win10\Verify\VerifyGeometry.exe`：退出码 `0`（9 零件 + 2 装配质量/体积/面积/重心/特征与 `baseline.txt` 散列 100% 相同）。
   - 优化版保存 `01.prt.1` 原版 J-Link `Inspect.class` 核验：`PASS`（结果摘要 SHA-256 `A4C359E431D219CE44CDDC62F05CA44254060FD41CA640920AA0237895C0EDCA`，2 特征、0 失败）。
   - `Win10\core.sha256`：189/189 原版核心文件 `mismatches = 0`。


---

## 第七章：Stage 5 — 200 万面级超大 STL（`07.stl`）4 GB 大地址空间与 512 MB VBO 适配

### 7.1 故障现象与根因定位
- 测试模型 `07.stl`（95.13 MB，**1,995,058 三角面**，约为 `01.stl` 的 2.32 倍）在原版 32 位 `xtop.exe` 下导入完成 `1,995,058` 面后即崩溃退出 `-1`。
- 检查 `std.out` 与 `trail.txt` 定位出确切报错：
  - `Serious error - out of virtual memory. Starting recovery attempt.`
  - `Exception - code was -1073741819.`
- 反汇编 `manage_memory`（`0x651000..0x65124b`）证实其底层调用标准 VC6 CRT `malloc`（`0x41ee46`），当 32 位虚拟地址空间耗尽返回 `NULL` 时触发 `0x6511d9` 报错。
- 检查 `i486_nt\obj\xtop.exe` PE 头发现：`PE=0x100`，`Characteristics`（文件偏移 `0x116`）为 **`0x010F`**，未开启 `IMAGE_FILE_LARGE_ADDRESS_AWARE (0x0020)`，导致 32 位进程在 64 位 Windows 10/11 上被硬限制在 **2.0 GB** 虚拟地址空间（开启后可获得完整 **4.0 GB**）。同时确认 `xtop.exe` 唯一 `GlobalMemoryStatus` 调用点（`0x006D5C80`）使用无符号比较（`cmp`/`sbb`），不存在 >2 GB 有符号溢出。
- 此外，`07.stl` 单份 VBO 占 `137.0 MB`（双份 `274 MB`），超过原先 `256 MB` 的 `VBO_MAX_VRAM_BYTES` 预算。

### 7.2 零改动原版核心修复方案
1. **`Win10/BuildXtopLaa.ps1`**：校验原版 `i486_nt\obj\xtop.exe` 的 SHA-256（`1BE08AD9...`）与 PE 头特征后，生成同目录独立副本 `i486_nt\obj\xtop_laa.exe`，仅翻转文件偏移 `0x116` 处 1 比特（`0x010F -> 0x012F`，代码字节 0 改动）。原版 `xtop.exe` 100% 原始保留，`core.sha256` 189/189 全通过。
2. **启动器无感切换（`Win10/Run.cs`）**：`BatchFile()` 检测到 `i486_nt\obj\xtop_laa.exe` 存在时（未传 `--no-laa`），在会话临时 `proe2001.bat` 副本中自动切换调用 `xtop_laa.exe`。
3. **显存预算扩容（`opengl32_compat.c`）**：`VBO_MAX_VRAM_BYTES` 提升至 `512 MB`。

### 7.3 `07.stl`（1,995,058 面）端到端实测结果
- **完整导入 + 着色 + 选中高亮 + 取消 + 重画 + 旋转 + 保存 447.8 MB `07.prt.1`**：总耗时 **34.5 秒**，`EXIT_CODE = 0`，`std.out` 零错误。
- **性能与显存实测**：平均着色帧耗时 **`12.19 ms/帧`（~82 FPS）**，`VBO_Cache` 46 命中 / 2 上传（绘制 9,576 万三角面仅耗时 `0.08 ms`，占用 `274 MB` VRAM），`glFlush(FRONT)` 合并 **8,985,874 次**仅耗时 `0.19 ms`。
- **全量回归**：`--check`（`0`）、`--display-check`（`0`）、`VerifyGeometry.exe`（`PASS`，`SHA-256 = B179B153...`）、`core.sha256`（189/189，`0` 差异）全部通过。


### 7.4 硬件自适应显存预算与 32 位 VA 实时防溢出保护
- **32 位寻址物理边界**：`xtop.exe` 为 32 位 x86 可执行文件，单个进程可直接寻址的数学理论极限为 $2^{32} = 4\text{ GB}$；开启 `LARGEADDRESSAWARE` 后的 `xtop_laa.exe` 在 64 位 Windows 10/11 上已达到 32 位架构的完整 4 GB 上限。
- **自适应 GPU VBO 预算（64 槽位）**：`opengl32_compat.c` 通过 `GlobalMemoryStatusEx` 与 `GL_NVX_gpu_memory_info`（`0x9047`/`0x9049`）/ `GL_ATI_meminfo`（`0x87FB`）自动读取物理内存、进程 VA 容量与物理显卡显存，在 4 GB LAA + 32 GB 物理内存 + 6 GB RTX 3050 环境下自动将显存缓存预算扩展至 **1,024 MB**（非 LAA 2 GB 模式下自动保守锁定 `256 MB`；支持 `PROE_GL_VRAM_MB` 手动覆盖 `64..2048 MB`）。
- **实时 VA 压力保护**：每次 VBO 上传前检查实时 `ullAvailVirtual`，低于 `768 MB` 自动收缩预算并 LRU 淘汰旧缓存，低于 `384 MB` 跳过缓存直通绘制，确保显存缓存绝不会挤占 `xtop_laa.exe` 导致 OOM。
