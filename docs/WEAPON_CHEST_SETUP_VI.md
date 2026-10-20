# Rương quay vũ khí

## Chơi thử

Mở `Assets/Scenes/SampleScene.unity`. Một rương mẫu nằm bên phải điểm xuất phát của Player. Đến gần và nhấn **E** để mở. Sau hiệu ứng mở, vũ khí xuất hiện cạnh rương; nhấn **E** lần nữa khi chạm vùng nhặt để trang bị. Món đang cầm sẽ được thả xuống theo cơ chế cũ.

Nếu nhiều rương cùng ở trong phạm vi, E ưu tiên rương đóng gần nhất. Giữ phím không mở thêm rương. Một lần mở chỉ tạo một món. Rương mở rồi giữ nguyên đến hết lượt; tắt/bật object không quay lại.

Player trong SampleScene có **Restart On Death**: khi HP về 0, màn tự tải lại sau **1.5 giây**. Chỉnh **Restart Delay** trên component để đổi thời gian. Scene phải được lưu và có trong Build Settings. Tải lại màn sẽ dọn thưởng cũ và tạo lại rương đóng. Việc rơi khỏi map chưa tự gây sát thương hoặc chết; đây vẫn là cơ chế chết theo Health.

## Chỉnh tỷ lệ

Chọn `Assets/Weapons/Chest/DefaultWeaponLootTable.asset` trong Project:

- **Weapons**: danh sách WeaponData được phép rơi từ các rương sử dụng bảng này.
- **Common / Rare / Epic / Legendary Weight**: trọng số tương đối. Không bắt buộc tổng bằng 100. Đặt 0 để tắt một nhóm.
- **Actual Drop Chances**: xác suất thực tế sau khi bỏ nhóm không có vũ khí hợp lệ và chuẩn hóa lại.

Ví dụ 60/25/12/3 cho kết quả 60%/25%/12%/3% khi cả bốn nhóm đều có vũ khí hợp lệ. Nếu Legendary chưa có món nào, nhóm này bị bỏ và ba nhóm còn lại có tỷ lệ lần lượt khoảng 61.86%/25.77%/12.37%.

Trong một nhóm, mỗi vũ khí có cơ hội bằng nhau. Rare 25% và có 5 món Rare thì mỗi món có xác suất tổng 5%. Tham chiếu một WeaponData lặp nhiều lần không làm tăng xác suất món đó. Hai WeaponData khác nhau được xem là hai mục riêng, nên mỗi vũ khí nên có một asset dữ liệu và ID riêng.

Inspector cảnh báo mục trống, ID trùng, thiếu prefab/spell và nhóm rỗng. Nếu toàn bộ bảng không hợp lệ hoặc không có nhóm trọng số dương, rương không mở và Console báo lý do.

## Tạo hoặc đổi độ hiếm vũ khí

1. Trong Project, chọn **Create → Game → Weapon Data**.
2. Điền **Weapon Id**, **Display Name**, **Icon**; chọn **Rarity** và gắn **Weapon Prefab**.
3. Prefab phải có component Weapon và collider nhặt đang bật, GameObject đang active. Spell Prefab cũng phải có component SpellProjectile đang bật và GameObject đang active.
4. Thêm WeaponData vào **Weapons** của bảng thưởng cần dùng.

Đổi **Rarity** trên WeaponData bất cứ lúc nào để chuyển món sang nhóm khác cho những lần quay tiếp theo. Không cần tạo lại prefab hoặc sửa code. Bốn mức hiện có là Common, Rare, Epic và Legendary; thêm một loại mức mới ngoài danh sách này cần cập nhật code.

Dữ liệu mẫu trong `Assets/Weapons/Chest/Data/`: Wand (Common), BookGreen (Rare), LightningBook (Epic). Đây là cấu hình ban đầu cho ba prefab đã có; bạn có thể đổi mức và trọng số. Chưa có món Legendary mẫu nên Inspector sẽ báo nhóm này đang bị bỏ.

## Tạo thêm rương

Kéo `Assets/Weapons/Chest/WeaponChest.prefab` vào scene. Trên component **Weapon Chest**:

- **Loot Table**: chọn bảng thưởng. Nhiều rương có thể dùng chung bảng.
- **Reward Spawn Point**: Transform con xác định nơi thả thưởng. Đặt gần nền và trong tầm nhặt, tránh trong tường hoặc vực. Vũ khí không tự rơi theo trọng lực nếu prefab hiện tại không có Rigidbody2D phù hợp.
- **Opening Duration**: thời gian chờ trước khi thả thưởng, mặc định 0.45 giây; 0 để mở ngay.
- **Closed Sprite / Opened Sprite**: hình trạng thái đóng/mở.
- **Box Collider 2D**: vùng tương tác trigger, nên rộng hơn hình rương.

Muốn rương cao cấp có tỷ lệ riêng: **Create → Game → Weapon Loot Table**, cấu hình danh sách/trọng số rồi gán bảng mới vào rương đó.

Sprite và animation rương hiện là mẫu đơn giản để chơi thử. Có thể thay bằng art riêng. Nếu dùng Animator tùy chỉnh, state mở có tên **Chest_Open**; thời gian thả thưởng vẫn do **Opening Duration** quyết định.

Menu **Tools → Weapons → Create Chest Assets** bổ sung asset mẫu còn thiếu và giữ nguyên cấu hình các asset đã có. Menu **Tools → Weapons → Add Chest Near Player** thêm rương cạnh Player trong scene đang mở và bổ sung RestartOnDeath nếu thiếu; thay đổi scene hỗ trợ Undo.

## Kiểm tra

- Logic combat: `dotnet run --project Tests/CombatTests/CombatTests.csproj`.
- Unity Play Mode: `Tests/Unity/Run-CombatVerification.ps1`. Chạy trong project bản sao tại Temp; không chạy/dừng Play Mode của Editor dự án chính.
- Kết quả chi tiết: `Temp/CombatVerification/combat-verification-results.txt`.

Không tự quét toàn bộ thư mục vũ khí: muốn một món có thể xuất hiện, phải đưa WeaponData của nó vào bảng thưởng.
