# Màn rừng chơi được

Scene chính: `Assets/_Scenes/New map.unity`.

## Luồng chơi

`Menu → Play → New map → Finish Sign → BossArena → hạ Demon Slime → Level Complete`.

Người chơi có thể chọn **Play Again** hoặc **Main Menu** ở cả bảng thắng và Game Over. Hết máu hoặc ra ngoài vùng chơi sẽ hiện Game Over. Màn kết thúc sẽ dừng thời gian và ngắt điều khiển/tấn công; một lượt chỉ nhận một kết quả.

Menu đứng đầu danh sách build. Các scene SampleScene và SampleScene_Scaled vẫn được giữ.

## Nội dung đã ghép

- Player tại mốc Player Start, có sẵn đũa phép mặc định khi bắt đầu và khi chơi lại.
- Camera theo nhân vật và giới hạn trong bản đồ.
- HUD máu, mục tiêu tới cổng và hướng dẫn phím.
- Trên đường đến cổng có ba Imp Red và ba Axe Demon Red.
- Bốn rương tại x=6, 35, 76 và 105. Rương chỉ quay Firebook, StoneBook và LightningBook, mỗi sách có tỉ lệ 1/3.
- Khi người chơi còn sống chạm Finish Sign, game chuyển sang BossArena và giữ nguyên máu cùng vũ khí đang cầm. Chọn Play Again trong đấu trường sẽ bắt đầu lại trận boss.
- Bảng kết quả nằm trên bảng quay rương, kể cả khi người chơi chết giữa lượt quay.

Nhân vật được lấy từ SampleScene rồi chỉnh kích thước/tốc độ cho map này: scale `(0.4755, 0.426, 1)`, tốc độ 5, lực nhảy 10, trọng lực 2 và tốc độ dash 12. Máu và số lượt nhảy giữ theo nhân vật nguồn lúc ghép (hiện 1 máu, 3 lượt nhảy). Có thể chỉnh riêng Player trong New map mà không ảnh hưởng scene cũ.

## Thử trong Unity

1. Mở `Assets/_Scenes/Menu.unity`, nhấn Play rồi chọn Play trong menu.
2. A/D di chuyển, Space nhảy, Shift dash.
3. E mở rương/nhặt vũ khí; chuột trái/phải dùng hai kỹ năng.
4. Đi tới biển cuối map để gặp boss. Hạ boss để thắng. Thử rơi xuống vực để kiểm tra Game Over.
5. Kiểm tra Play Again và Main Menu ở hai bảng kết quả.

## Kiểm tra tự động

```powershell
dotnet run --project Tests/CombatTests/CombatTests.csproj
& Tests/Unity/Run-CombatVerification.ps1 -VerificationMethod LevelFlowVerification.Run
```

Mở dự án bằng Unity 6000.3.24f1 một lần để tải các gói trước khi chạy kiểm tra Unity. Nếu cần, truyền `-UnityPath` với đường dẫn tới Unity.exe. Kiểm tra chạy trong `Temp/CombatVerification`, gồm menu, nhân vật, vũ khí, camera, di chuyển, chuyển màn, trận boss, giới hạn map, chết, chơi lại, về menu và thứ tự hiển thị UI khi rương đang quay.

Phần thử vượt địa hình tạm dừng quái để kiểm tra đường đi riêng. Độ khó chiến đấu cần chơi thử với quái hoạt động.

Bộ `CombatIntegrationVerification.Run` kiểm tra vị trí rương, kiếm, bảng thưởng và chiến đấu. Dùng `LevelFlowVerification.Run` cho luồng chơi qua hai màn hoặc `CombatIntegrationVerification.RunSkills` cho kỹ năng.

`Tools → Level → Set Up Playable Forest Map` là công cụ ghép ban đầu. Chạy lại giữ bố trí gameplay đã có; không dùng nó để đặt lại lượt chơi, hãy dùng Play Again.
