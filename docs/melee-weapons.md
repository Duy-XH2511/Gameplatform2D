# Hai kiếm mẫu

Mở `Assets/_Scenes/SampleScene.unity`. Trong Hierarchy, tìm `FireSword_Demo` tại (-15.97, 14.33) và `FrostSword_Demo` tại (-13.55, 13.97). Cả hai nằm về bên phải điểm xuất hiện.

- **Hỏa Kiếm (FireSword):** vệt chém cam; đòn thường 2 sát thương / 0.28 giây, tầm 1.25; đòn mạnh 4 sát thương, tầm 1.6, hồi 3 giây.
- **Băng Kiếm (FrostSword):** vệt chém xanh; đòn thường 2 sát thương / 0.24 giây, tầm 1.15; đòn mạnh 3 sát thương, tầm 1.4, hồi 2.5 giây.

Nhấn **E** khi chạm vùng nhặt kiếm. **Chuột trái** chém nhanh; **chuột phải** chém mạnh. Giữ các phím di chuyển/nhảy như cũ trong lúc chém; bấm lướt để hủy đòn. Mỗi lần bấm ra một đòn, có nhớ tối đa một lệnh trong 0.15 giây để nối nhịp. Hướng chém theo hướng hiện tại của nhân vật.

Mỗi nhát có lấy đà, khoảng gây sát thương và thu đòn. Một địch có nhiều collider vẫn chỉ mất máu một lần trong một nhát. Địch đi vào vùng chém trong khoảng gây sát thương vẫn có thể trúng. Địa hình Ground/Wall chặn đòn. Nhát đang đánh bị hủy khi đổi/thả kiếm, dash, tắt Player/Weapon hoặc chết.

Đây là hai mẫu khác tốc độ, tầm chém và hình ảnh; chưa có thiêu đốt, làm chậm, combo hay âm thanh riêng.

## Chỉnh trong Unity

- Prefab: `Assets/Weapons/Melee/Prefabs/FireSword.prefab` và `FrostSword.prefab`.
- Trong `Weapon → Primary Skill / Secondary Skill`: chỉnh `Damage`, `Cooldown`, `Windup`, `Active Duration`, `Cast Duration`, `Radius`, `Forward Offset`, `Effect Color`.
- `Melee Held Offset` và `Held Local Scale`: chỉnh vị trí tay cầm và kích thước khi cầm. Animation chỉ xoay kiếm, không đổi vị trí tay cầm.
- Animation ở `Assets/Weapons/Melee/Animations`. Khi đổi thời gian đòn, căn lại animation để đoạn quét khớp với `Windup` và `Active Duration`.
- `WeaponData` ở `Assets/Weapons/Melee/Data`; hai kiếm có độ hiếm Rare và không được tự thêm vào bảng rương ba sách.
- Menu `Tools → Weapons → Create Sample Swords` tạo tài nguyên còn thiếu; `Add Sample Swords Near Player` thêm hai kiếm mẫu vào scene đang mở. Menu không ghi đè prefab/dữ liệu kiếm đã có.

## Kiểm tra

```powershell
dotnet run --project Tests/CombatTests/CombatTests.csproj
& Tests/Unity/Run-CombatVerification.ps1 -VerificationMethod CombatIntegrationVerification.RunMelee
& Tests/Unity/Run-CombatVerification.ps1 -VerificationMethod CombatIntegrationVerification.RunRuntime
```

`RunMelee` kiểm tra cận chiến và hai prefab kiếm. `RunRuntime` kiểm tra chiến đấu, kỹ năng, rương và hồi sinh. Lệnh mặc định còn kiểm tra vị trí các rương và kiếm trong vùng chơi của SampleScene.
