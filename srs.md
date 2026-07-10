Mình nghĩ ý tưởng này **đủ tốt để làm thành một open-source nổi bật**. Hiện nay NirSoft, Autoruns đều mạnh nhưng UX rất cũ. Nếu làm theo hướng **Raycast + Windows Settings + Registry Editor** thì sẽ khác biệt hoàn toàn.

Mình sẽ đặt tên dự án là:

> **ContextHub** *(Windows Context Menu Manager)*

---

# Software Requirements Specification (SRS)

Version: 1.0

Project: ContextHub

Platform: Windows 11 (Windows 10 hỗ trợ một phần)

Language:

* C#
* .NET 9
* WinUI 3

Architecture:

Clean Architecture + MVVM

---

# 1. Vision

## Problem

Windows Context Menu hiện nay:

* quá dài
* nhiều phần mềm tự thêm menu
* không biết menu nào đến từ đâu
* muốn xóa phải dùng Registry
* ShellExView rất khó dùng
* Autoruns giao diện cũ

Người dùng cần một phần mềm:

> "Hiển thị menu chuột phải đúng như ngoài Explorer, chỉ cần click để bật/tắt."

---

# 2. Goals

ContextHub cho phép:

✅ Preview context menu

✅ Enable/Disable

✅ Rename

✅ Reorder

✅ Group

✅ Search

✅ Backup

✅ Restore

✅ Export

---

# 3. Scope

Quản lý:

✓ File

✓ Folder

✓ Directory Background

✓ Drive

✓ Desktop

✓ All Files (*)

✓ Custom Extension

✓ Windows 11 IExplorerCommand

✓ Shell Extension

✓ Registry Shell

---

# 4. Personas

Developer

Power User

Designer

IT Admin

---

# 5. Feature List

---

## Dashboard

Hiển thị:

```
Folder
──────────────────

☑ Open

☑ Open in Terminal

☑ Cursor

☑ VSCode

☑ Git Bash

☑ WinRAR

☑ ShareX

☑ TortoiseGit

☑ PowerRename
```

---

## Search

Search realtime

```
cursor
```

↓

```
Cursor

Cursor Preview

Cursor AI
```

---

## Filter

By

* Folder
* File
* Drive
* Desktop
* Background
* Hidden
* Disabled
* Microsoft
* Third-party

---

## Category

Sidebar

```
Explorer

Folder

File

Background

Drive

Desktop

Extensions

Shell Extensions

Commands

Backup
```

---

# 6. Preview

Đây là feature mạnh nhất.

Render giống Explorer.

```
Open

Open in Terminal

────────────

Cursor

VS Code

Visual Studio

────────────

Git Bash

Git GUI

────────────

WinRAR ▶

────────────

Properties
```

Realtime.

---

# 7. Detail Panel

Click

Cursor

Hiện

```
Name

Open with Cursor

Source

Registry

Location

HKCR\Directory\shell

Command

cursor.exe "%1"

Icon

cursor.ico

Enabled

YES

Vendor

Cursor

Created

2026

```

---

# 8. Toggle

```
☑ Cursor

☑ VSCode

☒ Git GUI

☒ MPC

☑ WinRAR
```

Apply ngay.

---

# 9. Group

Ví dụ

```
IDE

▶

Cursor

VSCode

Visual Studio

IntelliJ

CLion

Windsurf
```

Windows Explorer chỉ hiện

```
Open IDE ▶
```

---

# 10. Rename

```
Open with Cursor

↓

Open in Cursor
```

---

# 11. Icon

Thay icon.

---

# 12. Order

Drag

```
Cursor

↓

VSCode

↓

Git Bash
```

---

# 13. Backup

One click

```
Backup.reg
```

---

# 14. Restore

Import

```
Backup.reg
```

---

# 15. Export

JSON

```
context.json
```

---

# 16. Compare

```
Current

Backup

Diff
```

---

# 17. Conflict Detection

Ví dụ

Có

```
Open with Code

Open with VSCode
```

↓

Đề xuất

Duplicate

---

# 18. Recommendation Engine

Phát hiện

```
VSCode

Cursor

Windsurf

Trae

```

↓

Đề xuất

```
Group IDE

Recommended
```

---

# 19. Analytics

Hiển thị

```
43 Menu

12 Hidden

31 Visible

18 Third-party

13 Microsoft
```

---

# 20. Registry Viewer

Hiện

```
HKCR

Directory

shell

OpenWithCursor
```

Readonly.

---

# 21. Shell Extension

Đọc

```
COM CLSID

Friendly Name

DLL

Company

Signed
```

---

# 22. Explorer Restart

Nút

```
Restart Explorer
```

---

# 23. Undo

Ctrl+Z

---

# 24. Restore Default

Một click.

---

# 25. Snapshot

```
Today

Yesterday

Last Week
```

Rollback.

---

# 26. Startup Scan

Thông báo

```
3 new context menus detected

Cursor

GitHub Desktop

Docker
```

---

# 27. Notification

```
VSCode vừa thêm menu mới.

Hide?
```

---

# 28. Security

Chỉ hiện

Microsoft Signed

Unsigned

Unknown

---

# 29. Theme

Light

Dark

System

---

# 30. Localization

EN

VN

JP

CN

---

# 31. Settings

Hide Microsoft

Hide Disabled

Auto Backup

Restart Explorer Automatically

---

# Architecture

```
UI (WinUI)

↓

ViewModel

↓

Service

↓

RegistryService

↓

ShellExtensionService

↓

PreviewRenderer

↓

Windows API
```

---

# Project Structure

```
ContextHub

src

ContextHub.App

ContextHub.UI

ContextHub.Core

ContextHub.Domain

ContextHub.Infrastructure

Registry

Shell

Preview

Backup

Restore

Export

Native

WindowsApi

Tests

Installer
```

---

# Database

SQLite

```
Profiles

Snapshots

Settings

Pinned

History
```

---

# Registry Layer

Wrapper

```
RegistryReader

RegistryWriter

RegistryBackup

RegistryTransaction
```

---

# Native Layer

PInvoke

```
SHChangeNotify

RestartExplorer

IconExtractor

COM Enumerator

Known Folder API
```

---

# Roadmap

## v1

* Enable/Disable
* Search
* Preview
* Backup

---

## v2

* Group
* Rename
* Order

---

## v3

* Monitor
* Recommendation
* Snapshot

---

## v4

* Plugin SDK

---

# Điểm khác biệt lớn nhất so với các công cụ hiện có

Thay vì chỉ liệt kê các khóa Registry hoặc Shell Extension như ShellExView hay Autoruns, **ContextHub sẽ xây dựng một mô hình "Context Menu" thống nhất**. Mỗi mục trong menu (MenuItem) là một thực thể duy nhất, bất kể nó đến từ Registry, COM Shell Extension hay IExplorerCommand. Người dùng chỉ làm việc với các mục menu trực quan, còn ứng dụng tự quyết định cách ánh xạ và chỉnh sửa nguồn dữ liệu bên dưới. Điều này mở đường cho các tính năng như kéo thả sắp xếp, gom nhóm, xem trước menu theo thời gian thực và hệ thống plugin trong tương lai mà các công cụ hiện tại gần như không hỗ trợ. Đây sẽ là lợi thế cạnh tranh lớn nhất của dự án.
