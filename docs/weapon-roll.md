# Quay vũ khí khi mở rương

Từ 08/12/2026, cả ba bảng rương (mặc định, MyChests và bản sao của SampleScene_Scaled) chỉ quay **Firebook, StoneBook, LightningBook**, mỗi sách có tỉ lệ **1/3**. Tạo lại kiếm mẫu không thêm kiếm vào bảng rương.

Ba sách có chiều cao tối đa khoảng 0.65 đơn vị trên mặt đất. Khi đổi/thả sách, kích thước ban đầu được khôi phục thay vì giữ scale từ tay nhân vật. Các bản sao sách riêng của scene Scaled cũng dùng kích thước này.

Mở rương bằng thao tác tương tác hiện có. Rương tự tạo một dải UI ngang giữa màn hình, không cần gắn Canvas hoặc đổi scene thủ công.

- Icon chạy từ phải sang trái, nhanh rồi chậm dần, dừng ở vạch vàng giữa dải.
- Phần thưởng được chọn một lần bằng `WeaponLootTable` trước khi quay. Các icon còn lại chỉ tạo hiệu ứng.
- Ô trúng thưởng sáng lên trong 1,1 giây rồi dải tự đóng. Không có panel kết quả.
- Vũ khí được thả tại `Reward Spawn Point` khi quay xong, dùng lại cơ chế nhặt hiện có.
- Trong Inspector của `WeaponChest`, chỉnh `Roll Duration` (mặc định 3,5 giây). Đặt bằng 0 để bỏ hiệu ứng quay.
- Tỉ lệ vẫn chỉnh trong loot table; icon dùng `WeaponData.Icon`, hoặc sprite của prefab nếu chưa gán icon.
- Tắt cả GameObject rương sẽ ẩn và tạm dừng lượt quay; bật lại tiếp tục cùng phần thưởng. Đổi scene sẽ xóa UI cùng rương.

Kiểm thử Unity riêng cho lượt quay:

```powershell
& Tests/Unity/Run-CombatVerification.ps1 -VerificationMethod WeaponRollVerification.Run
```
