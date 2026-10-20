# Weapon Chest Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Rương chọn độ hiếm theo trọng số, chọn đều vũ khí cùng nhóm, thả thưởng để tự nhặt và reset khi chơi lại màn.

**Architecture:** Tận dụng WeaponData và input nhặt E. WeaponLootTable chịu trách nhiệm lọc/quay; WeaponChest giữ tiến trình mở; RestartOnDeath tải lại scene. Editor hỗ trợ xem xác suất, cảnh báo và tạo asset mẫu.

**Tech Stack:** Unity 6000.3.24f1, C#, Input System, kiểm thử Unity Play Mode trong project tạm hiện có.

**Spec:** `docs/superpowers/specs/2026-10-21-weapon-chest-design.md`

## Global Constraints

- Common, Rare, Epic, Legendary; chỉnh mức trên WeaponData, chỉnh trọng số trên bảng thưởng.
- Mỗi rương một lần/lượt, một phần thưởng; không tự nhặt hoặc quay lại khi tắt/bật.
- Loại nhóm rỗng và trọng số không hợp lệ, chuẩn hóa trên nhóm còn lại, chọn đều món hợp lệ không lặp tham chiếu.
- Chơi lại bằng tải lại scene, dọn thưởng cũ cùng scene. Không thêm dependency.
- Người dùng đã duyệt tài liệu và yêu cầu code ngay. Thực hiện trực tiếp trong checkout Unity hiện tại trên nhánh codex/weapon-chest; không dừng để xin lại quyền triển khai hoặc sao chép checkout Unity.

## Review Focus

- Thiếu prefab/spell, ID hoặc tham chiếu trùng: cảnh báo đúng, không tăng xác suất món trùng.
- Các ranh giới ngẫu nhiên 0/1 và trọng số lớn: không bỏ sót nhóm, không tràn tổng.
- Giữ E, nhiều rương và vũ khí chồng nhau: một input chỉ làm một việc, ưu tiên rương đóng gần nhất.
- Rương bị tắt/bật trong lúc mở và Player chết: không quay lại hoặc nhân thưởng.
- Reload scene sau chết: phần thưởng đã nhặt, đã thả, đang mở đều thuộc lượt cũ.

### Task 1: Bảng thưởng và kiểm thử xác suất

**Files:** Create `Assets/Weapons/Scripts/WeaponLootTable.cs`, `Assets/Weapons/Editor/WeaponLootTableEditor.cs`; create `Tests/Unity/WeaponChestVerification.cs`; modify `Tests/Unity/CombatIntegrationVerification.cs`, `Tests/Unity/Run-CombatVerification.ps1`.

**Interfaces:** `bool WeaponLootTable.TryRoll(out WeaponData reward)`; overload `TryRoll(float rarityRoll, float weaponRoll, out WeaponData reward)` nhận mẫu chuẩn hóa 0..1; `double GetProbability(WeaponRarity rarity)`; `List<string> GetWarnings()`.

- [x] Viết kiểm thử qua reflection để khi class còn thiếu báo FAIL rõ: nhóm Rare 25%, mỗi món Rare 5%, ranh giới 0/1 chọn đúng, nhóm 0/rỗng không trúng, món trùng không tăng số lựa chọn, prefab/spell lỗi bị lọc, giá trị âm/NaN/vô cực bị loại.
- [x] Chạy `Tests/Unity/Run-CombatVerification.ps1`, xác nhận FAIL vì chưa có bảng thưởng.
- [x] Viết bảng thưởng với bốn trọng số 60/25/12/3, dùng double cộng trọng số float để không tràn; kiểm tra đầu vào ngẫu nhiên; Inspector vẽ xác suất sau lọc và cảnh báo.
- [x] Chạy lại kiểm thử, mong đợi toàn bộ phép chọn phần thưởng PASS.

### Task 2: Rương, tương tác, chơi lại

**Files:** Create `Assets/Weapons/Scripts/WeaponChest.cs`, `Assets/Player/Scripts/RestartOnDeath.cs`; modify `Assets/Player/Scripts/Player.cs`, `Tests/Unity/WeaponChestVerification.cs`.

**Interfaces:** `WeaponChest.TryOpen(Player player)`, `WeaponChest.CanOpen`, `WeaponChest.State` với Closed/Opening/Opened; dùng Task 1 để lưu phần thưởng đúng một lần. `RestartOnDeath` đăng ký Health.Died và tải lại scene sau thời gian cấu hình.

- [x] Thêm test: E ưu tiên rương gần nhất, một nhấn không nhặt; rương chỉ sinh một món; tắt/bật giữ tiến trình; chết không mở được; bảng lỗi vẫn đóng; thưởng nhặt được bằng cơ chế đang có. Chạy và xác nhận FAIL trước khi viết component.
- [x] Thêm logic rương theo thời gian Update để tắt/bật không mất coroutine. Tách renderer hiển thị khỏi trigger tương tác. Thưởng sinh trong scene chứa rương.
- [x] Nối OnPickWeapon sang thao tác thử mở rương trước, nếu không có rương đóng thì nhặt như cũ. Giữ nguyên TryPickWeapon cho các caller khác.
- [x] Thêm restart sau chết, mặc định 1.5 giây; kiểm tra reload scene lưu trong project test và reset rương/thưởng kể cả rương đang mở.
- [x] Chạy bộ Unity, mong đợi toàn bộ combat và chest/restart checks PASS.

### Task 3: Asset dùng được trong dự án, hướng dẫn, kiểm tra cuối

**Files:** Create `Assets/Weapons/Editor/WeaponChestAssetGenerator.cs`, `Assets/Weapons/Chest/` (sprite mẫu, prefab, bảng thưởng, WeaponData cho prefab sẵn có), `docs/WEAPON_CHEST_SETUP_VI.md`; modify `Assets/Scenes/SampleScene.unity` (rương mẫu và RestartOnDeath trên Player); update harness để tạo asset và kiểm tra scene mẫu trong bản sao.

- [x] Thêm kiểm tra generator không ghi đè dữ liệu người dùng và prefab mẫu có cấu hình đủ.
- [x] Tạo asset mẫu bằng Unity trong project tạm, chuyển nguyên asset + meta về dự án. Sprite rương mẫu được vẽ bằng code Editor theo mẫu generator hiện có; không cần asset bên ngoài.
- [x] Đặt rương cạnh điểm xuất phát trong SampleScene, giữ thay đổi YAML tập trung. Thêm restart trên Player; kiểm tra scene trong bản sao Unity, không chạy/dừng Editor người dùng.
- [x] Viết hướng dẫn tiếng Việt: E mở/nhặt, chỉnh tỷ lệ, tạo WeaponData, dùng bảng riêng, restart và giới hạn sprite mẫu.
- [x] Chạy `dotnet run --project Tests/CombatTests/CombatTests.csproj`, bộ Unity và `git diff --check`. Review thay đổi trước khi bàn giao; sửa lỗi quan trọng rồi chạy kiểm tra liên quan.

## Execution record

Ledger: `Temp/WeaponChest/progress.md`. Ruling: user yêu cầu code trực tiếp sau duyệt thiết kế; thực hiện inline, không thêm vòng xin duyệt kế hoạch. Chỉ tạo commit khi các kiểm tra tương ứng có kết quả rõ ràng.
