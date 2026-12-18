#Requires -Version 5.1
$ErrorActionPreference = 'Stop'

$here = $PSScriptRoot
$root = Split-Path -Parent (Split-Path -Parent $here)
$outDll = Join-Path $root 'i486_nt\obj\opengl32.dll'
$buildDir = Join-Path $here 'build'
if (!(Test-Path -LiteralPath $buildDir)) { New-Item -ItemType Directory -Path $buildDir | Out-Null }

$mingwBin = 'D:\Qt\Tools\mingw1310_64\bin'
$gcc = Join-Path $mingwBin 'gcc.exe'
$ld = Join-Path $mingwBin 'ld.exe'
$dlltool = Join-Path $mingwBin 'dlltool.exe'
$objdump = Join-Path $mingwBin 'objdump.exe'
$sysGl = 'C:\Windows\SysWOW64\opengl32.dll'

# 1. Extract exact export table from SysWOW64\opengl32.dll
$dumpLines = & $objdump -p $sysGl
$exports = New-Object System.Collections.Generic.List[object]
$inTable = $false
foreach ($line in $dumpLines) {
    if ($line -match '\[Ordinal/Name Pointer\] Table') { $inTable = $true; continue }
    if ($inTable) {
        if ($line -match '^\s*\[\s*(\d+)\]\s+(\S+)') {
            $ord = [int]$Matches[1] + 1
            $name = $Matches[2]
            $exports.Add([PSCustomObject]@{ Ordinal = $ord; Name = $name })
        } elseif ($line -match '^\s*$') {
            if ($exports.Count -gt 0) { break }
        }
    }
}
if ($exports.Count -lt 300) { throw "Unexpected export count from SysWOW64 opengl32.dll: $($exports.Count)" }
Write-Output "Parsed $($exports.Count) exports from $sysGl"

# Hooked functions mapped to C symbols (stdcall decorated names for ld)
$hookMap = @{
    'wglCreateContext' = 'hook_wglCreateContext@4'
    'wglMakeCurrent'   = 'hook_wglMakeCurrent@8'
    'wglDeleteContext' = 'hook_wglDeleteContext@4'
    'glDrawBuffer'     = 'hook_glDrawBuffer@4'
    'glFlush'          = 'hook_glFlush@0'
    'glFinish'         = 'hook_glFinish@0'
    'glBegin'          = 'hook_glBegin@4'
    'glEnd'            = 'hook_glEnd@0'
    'glVertex3f'       = 'hook_glVertex3f@12'
    'glVertex3fv'      = 'hook_glVertex3fv@4'
    'glVertex3d'       = 'hook_glVertex3d@24'
    'glVertex2fv'      = 'hook_glVertex2fv@4'
    'glGetString'      = 'hook_glGetString@4'
    'glVertexPointer'  = 'hook_glVertexPointer@16'
    'glNormalPointer'  = 'hook_glNormalPointer@12'
    'glDrawArrays'     = 'hook_glDrawArrays@12'
    'glCallList'       = 'hook_glCallList@4'
    'glNewList'        = 'hook_glNewList@8'
    'glEndList'        = 'hook_glEndList@0'
    'glLogicOp'        = 'hook_glLogicOp@4'
    'glReadPixels'     = 'hook_glReadPixels@28'
    'glDrawPixels'     = 'hook_glDrawPixels@20'
    'glClear'          = 'hook_glClear@4'
    'glRectf'          = 'hook_glRectf@16'
    'glColor3f'        = 'hook_glColor3f@12'
    'glColor3fv'       = 'hook_glColor3fv@4'
    'glColor3ub'       = 'hook_glColor3ub@12'
    'glColor3ubv'      = 'hook_glColor3ubv@4'
    'glLineWidth'      = 'hook_glLineWidth@4'
    'glLineStipple'    = 'hook_glLineStipple@8'
    'glEnable'         = 'hook_glEnable@4'
    'glDisable'        = 'hook_glDisable@4'
    'glMatrixMode'     = 'hook_glMatrixMode@4'
    'glLoadIdentity'   = 'hook_glLoadIdentity@0'
    'glLoadMatrixf'    = 'hook_glLoadMatrixf@4'
    'glLoadMatrixd'    = 'hook_glLoadMatrixd@4'
    'glMultMatrixf'    = 'hook_glMultMatrixf@4'
    'glMultMatrixd'    = 'hook_glMultMatrixd@4'
    'glPushMatrix'     = 'hook_glPushMatrix@0'
    'glPopMatrix'      = 'hook_glPopMatrix@0'
    'glOrtho'          = 'hook_glOrtho@48'
    'glFrustum'        = 'hook_glFrustum@48'
    'glViewport'       = 'hook_glViewport@16'
    'glScissor'        = 'hook_glScissor@16'
    'glClipPlane'      = 'hook_glClipPlane@8'
    'glPushAttrib'     = 'hook_glPushAttrib@4'
    'glPopAttrib'      = 'hook_glPopAttrib@0'
}

# 2. Generate opengl32.def and gl_thunks.S
$defLines = New-Object System.Collections.Generic.List[string]
$defLines.Add('LIBRARY opengl32.dll')
$defLines.Add('EXPORTS')

$asmLines = New-Object System.Collections.Generic.List[string]
$asmLines.Add('.section .rodata')
for ($i = 0; $i -lt $exports.Count; $i++) {
    $n = $exports[$i].Name
    $asmLines.Add(".Lstr_${i}: .asciz `"$n`"")
}
$asmLines.Add('.align 4')
$asmLines.Add('.globl _g_export_names')
$asmLines.Add('_g_export_names:')
for ($i = 0; $i -lt $exports.Count; $i++) {
    $asmLines.Add("    .long .Lstr_${i}")
}
$asmLines.Add('.globl _g_export_count')
$asmLines.Add('_g_export_count:')
$asmLines.Add("    .long $($exports.Count)")

$asmLines.Add('.section .bss')
$asmLines.Add('.align 4')
$asmLines.Add('.globl _g_real_ptrs')
$asmLines.Add('_g_real_ptrs:')
$asmLines.Add("    .space $($exports.Count * 4)")

$asmLines.Add('.section .text')
for ($i = 0; $i -lt $exports.Count; $i++) {
    $e = $exports[$i]
    $n = $e.Name
    $ord = $e.Ordinal
    if ($hookMap.ContainsKey($n)) {
        $defLines.Add("    $n = $($hookMap[$n]) @$ord")
    } else {
        $sym = "proxy_exp_$i"
        $defLines.Add("    $n = $sym @$ord")
        $asmLines.Add(".globl _$sym")
        $asmLines.Add("_${sym}:")
        $asmLines.Add("    movl _g_real_ptrs+$($i * 4), %eax")
        $asmLines.Add("    testl %eax, %eax")
        $asmLines.Add("    jz .Lres_${i}")
        $asmLines.Add("    jmpl *%eax")
        $asmLines.Add(".Lres_${i}:")
        $asmLines.Add("    pushl `$$i")
        $asmLines.Add("    call _glcompat_resolve_idx@4")
        $asmLines.Add("    jmpl *%eax")
    }
}

$defPath = Join-Path $buildDir 'opengl32.def'
$asmPath = Join-Path $buildDir 'gl_thunks.S'
[System.IO.File]::WriteAllLines($defPath, $defLines, [System.Text.Encoding]::ASCII)
[System.IO.File]::WriteAllLines($asmPath, $asmLines, [System.Text.Encoding]::ASCII)

# 3. Generate minimal 32-bit Win32 import libraries via dlltool -m i386
$k32Def = @"
LIBRARY KERNEL32.dll
EXPORTS
    DisableThreadLibraryCalls@4
    InitializeCriticalSection@4
    DeleteCriticalSection@4
    EnterCriticalSection@4
    LeaveCriticalSection@4
    QueryPerformanceFrequency@4
    QueryPerformanceCounter@4
    GetEnvironmentVariableA@12
    GetModuleHandleA@4
    GetSystemDirectoryA@8
    LoadLibraryA@4
    LoadLibraryExA@12
    GetProcAddress@8
    VirtualProtect@16
    VirtualAlloc@16
    GetCurrentProcess@0
    FlushInstructionCache@12
    CreateFileA@28
    WriteFile@20
    CloseHandle@4
    InterlockedIncrement@4
    GetTickCount@0
    GetCurrentThreadId@0
    GlobalMemoryStatusEx@4
"@
$u32Def = @"
LIBRARY USER32.dll
EXPORTS
    GetSystemMetrics@4
"@
$g32Def = @"
LIBRARY GDI32.dll
EXPORTS
    GetPixelFormat@4
    DescribePixelFormat@16
    SetPixelFormat@12
    SwapBuffers@4
"@

[System.IO.File]::WriteAllText((Join-Path $buildDir 'k32.def'), $k32Def, [System.Text.Encoding]::ASCII)
[System.IO.File]::WriteAllText((Join-Path $buildDir 'u32.def'), $u32Def, [System.Text.Encoding]::ASCII)
[System.IO.File]::WriteAllText((Join-Path $buildDir 'g32.def'), $g32Def, [System.Text.Encoding]::ASCII)

& $dlltool -m i386 -f --32 -k -d (Join-Path $buildDir 'k32.def') -l (Join-Path $buildDir 'libk32.a')
if ($LASTEXITCODE -ne 0) { throw 'dlltool k32 failed' }
& $dlltool -m i386 -f --32 -k -d (Join-Path $buildDir 'u32.def') -l (Join-Path $buildDir 'libu32.a')
if ($LASTEXITCODE -ne 0) { throw 'dlltool u32 failed' }
& $dlltool -m i386 -f --32 -k -d (Join-Path $buildDir 'g32.def') -l (Join-Path $buildDir 'libg32.a')
if ($LASTEXITCODE -ne 0) { throw 'dlltool g32 failed' }

# 4. Compile 32-bit C + ASM
$cObj = Join-Path $buildDir 'opengl32_compat.o'
$sObj = Join-Path $buildDir 'gl_thunks.o'
$expObj = Join-Path $buildDir 'opengl32.exp'

& $gcc -m32 -O2 -Wall -Wextra -Wno-cast-function-type -fno-stack-protector -mno-stack-arg-probe -fno-builtin -c (Join-Path $here 'opengl32_compat.c') -o $cObj
if ($LASTEXITCODE -ne 0) { throw 'gcc C compile failed' }
& $gcc -m32 -c $asmPath -o $sObj
if ($LASTEXITCODE -ne 0) { throw 'gcc ASM compile failed' }

# Build export object from .def
& $dlltool -m i386 -f --32 -d $defPath -e $expObj
if ($LASTEXITCODE -ne 0) { throw 'dlltool exp failed' }

# 5. Link 32-bit PE DLL with zero CRT dependencies
& $ld -m i386pe --shared -e _DllMain@12 --enable-stdcall-fixup -s `
    -o $outDll $expObj $cObj $sObj `
    (Join-Path $buildDir 'libk32.a') (Join-Path $buildDir 'libu32.a') (Join-Path $buildDir 'libg32.a')
if ($LASTEXITCODE -ne 0) { throw 'ld link failed' }

Write-Output "Built: $outDll ($((Get-Item $outDll).Length) bytes)"
Get-FileHash -LiteralPath $outDll -Algorithm SHA256
