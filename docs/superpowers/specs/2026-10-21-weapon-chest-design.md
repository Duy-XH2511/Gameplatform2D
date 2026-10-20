# Thiết kế rương quay vũ khí

Ngày: 21/10/2026.

Trạng thái: người dùng đã duyệt tài liệu và yêu cầu triển khai ngày 21/10/2026. Kế hoạch tại `docs/superpowers/plans/2026-10-21-weapon-chest.md`.

## Mục tiêu và phạm vi

Người chơi đến gần rương, nhấn tương tác để mở và nhận một vũ khí ngẫu nhiên xuất hiện cạnh rương. Người chơi tự quyết định có nhặt hay không. Mỗi rương mở một lần trong mỗi lượt chơi. Khi chết và bắt đầu chơi lại màn, rương đóng lại và lần mở tiếp theo quay kết quả mới; kết quả mới vẫn có thể trùng kết quả trước.

Người làm game chỉnh độ hiếm trên từng vũ khí và trọng số từng độ hiếm trong Unity Inspector. Các vũ khí cùng độ hiếm có cơ hội bằng nhau. Bản đầu mở miễn phí, không cần chìa khóa. Không thêm tiền tệ, bảo hiểm gacha, kho đồ của người chơi, lưu trạng thái rương qua các lượt hay giao diện máy quay thưởng.

## Nền tảng hiện có

- `Assets/Weapons/Scripts/WeaponData.cs` là ScriptableObject, có ID, tên, icon, độ hiếm và prefab `Weapon`. Enum hiện có Common, Rare, Epic, Legendary. Tận dụng trường độ hiếm này; người dùng có thể đổi mức được gán trên asset. Thêm tên mức độ hiếm mới ngoài bốn mức hiện tại không thuộc bản đầu.
- `Assets/Combat/Weapon.cs` hỗ trợ nhặt, trang bị và thả. Prefab cần có spell hợp lệ để dùng được.
- `Assets/Player/Scripts/Player.cs` đã có `OnPickWeapon`, `TryPickWeapon`, `EquipWeapon`. Khi nhặt món mới, món đang cầm được thả ra.
- Kiểm tra script hiện tại chưa thấy luồng tải lại màn sau khi chết. Việc chết và việc bắt đầu lượt mới phải được phân biệt: rương chỉ reset khi bắt đầu lượt mới.

## Dữ liệu và trách nhiệm

### WeaponData

Giữ vai trò mô tả một vũ khí. Độ hiếm gán trên asset là nguồn dữ liệu duy nhất về nhóm của món đó. Không sao chép độ hiếm sang từng dòng trong bảng thưởng. Thay đổi asset được áp dụng cho các lần quay sau, không đổi phần thưởng đã được chọn hoặc đã xuất hiện.

### WeaponLootTable

Một ScriptableObject chứa danh sách `WeaponData` được phép rơi và trọng số không âm cho từng độ hiếm. Mỗi độ hiếm có đúng một trọng số. Nhiều rương có thể dùng chung bảng; rương khác loại có thể dùng bảng riêng.

Danh sách tham chiếu asset rõ ràng, không tự quét toàn bộ thư mục vũ khí. Một vũ khí xuất hiện nhiều lần trong cấu hình vẫn chỉ được tính một lần, dựa trên tham chiếu asset, và có cảnh báo để sửa dữ liệu. ID vũ khí nên duy nhất; ID trùng được cảnh báo, không dùng làm cơ chế tăng xác suất.

Bảng cung cấp thao tác thử chọn một `WeaponData`, trả về thất bại nếu không còn lựa chọn hợp lệ. Logic chọn phần thưởng độc lập với animation và việc sinh GameObject để có thể kiểm tra riêng.

### WeaponChest

Component trên prefab rương quản lý vùng tương tác, bảng thưởng, điểm sinh vũ khí, phần hiển thị đóng/mở và tiến trình mở. Rương không tự trang bị vũ khí cho Player.

Ba trạng thái: Closed → Opening → Opened. Chỉ Closed được bắt đầu mở. Trạng thái Opening khóa tương tác ngay trước khi chạy hiệu ứng. Chỉ một thao tác hoàn tất được phép sinh phần thưởng.

## Quy tắc xác suất

1. Lọc danh sách vũ khí: bỏ tham chiếu rỗng, prefab thiếu hoặc prefab không có spell hợp lệ; loại tham chiếu vũ khí lặp.
2. Nhóm các vũ khí còn lại theo độ hiếm hiện tại.
3. Chỉ giữ nhóm có ít nhất một vũ khí hợp lệ và trọng số dương, hữu hạn. Trọng số 0 tắt nhóm; giá trị âm, NaN hoặc vô cực là cấu hình lỗi và bị loại cùng cảnh báo.
4. Quay một nhóm theo trọng số tương đối, sau đó chọn đều một vũ khí trong nhóm.

Xác suất nhóm bằng trọng số nhóm chia tổng trọng số các nhóm đang đủ điều kiện. Xác suất một món bằng xác suất nhóm chia số vũ khí hợp lệ trong nhóm.

Ví dụ trọng số Common/Rare/Epic/Legendary là 60/25/12/3, tất cả nhóm có vũ khí: Rare chiếm 25%. Nếu Rare có 5 món, mỗi món chiếm 5% trên mỗi lần mở. Nếu Legendary chưa có vũ khí, tổng trọng số hợp lệ là 97 và Rare chiếm 25/97. Inspector hiển thị tỷ lệ thực tế sau khi lọc và cảnh báo nhóm cấu hình có trọng số nhưng chưa có vũ khí hợp lệ. Không bắt người dùng nhập tổng bằng 100.

Nếu không có lựa chọn hợp lệ, rương giữ Closed, không chạy hiệu ứng thành công và không sinh phần thưởng; lỗi được báo trong Editor/Console.

## Tương tác và nhận thưởng

Tận dụng luồng input nhặt hiện có: mỗi lần nhấn chỉ làm một hành động. Nếu có rương Closed trong phạm vi, ưu tiên mở rương gần nhất; nếu không thì giữ hành vi nhặt vũ khí. Rương Opening hoặc Opened không chặn việc nhặt. Player đã chết không mở rương.

Khi mở hợp lệ, chọn và lưu một phần thưởng duy nhất, chuyển Opening rồi chạy animation. Kết thúc thời gian mở cấu hình trên rương, sinh prefab ở điểm thưởng và chuyển Opened. Animation không quay lại kết quả. Điểm sinh phải ở vị trí nhặt được trên nền; không thêm lực ném ngẫu nhiên trong bản đầu. Player đi ra xa trong lúc mở không hủy kết quả.

Có thể cấu hình thời gian mở bằng 0 để kiểm tra luồng không có animation. Nếu rương bị tắt rồi bật lại trong cùng lượt khi đang Opening, tiếp tục hoàn tất phần thưởng đã chọn, không quay lại và không tạo bản sao. Việc bật lại component không được xem là lượt mới.

Nếu việc sinh phần thưởng thất bại, rương không báo thành công; quay về Closed sau khi dọn tiến trình lỗi và ghi thông báo. Không được sinh một phần thưởng khác trong cùng thao tác để che lỗi cấu hình.

## Chơi lại màn

Ranh giới lượt mới của bản đầu là tải lại scene màn chơi. Scene mới tạo rương Closed; các vũ khí sinh trong lượt cũ, kể cả món đã nhặt hoặc thả lại, bị dọn cùng scene. Không đặt rương hoặc phần thưởng vào `DontDestroyOnLoad` và không lưu trạng thái mở vào asset ScriptableObject.

Nếu người chơi chết trong lúc rương mở, thao tác chết tự nó không reset rương. Khi tải lại màn để chơi tiếp, tiến trình mở cũ kết thúc cùng scene và không được sinh thưởng sang scene mới.

Do chưa có luồng chơi lại trong các script được kiểm tra, kế hoạch triển khai cần bao gồm điểm gọi tải lại scene sau khi chết nếu dự án vẫn chưa có tại thời điểm thực hiện. Chỉ cần cơ chế bắt đầu lại lượt đủ dùng, không mở rộng sang menu hoặc hệ thống checkpoint. Không reset rương chỉ vì Player đi xa hoặc object được bật lại.

## Kiểm tra nghiệm thu

- Trọng số chỉ bật một nhóm thì luôn chọn đúng nhóm đó; trọng số 0 không bao giờ được chọn.
- Với nguồn ngẫu nhiên có thể kiểm soát, kiểm tra ranh giới các khoảng trọng số và khả năng chọn từng món trong cùng nhóm; không dùng kiểm tra thống kê ngẫu nhiên dễ thất bại làm bằng chứng duy nhất.
- Nhóm rỗng, prefab lỗi, tham chiếu lặp, trọng số lỗi và toàn bộ bảng không hợp lệ được xử lý theo quy tắc ở trên.
- Thêm vũ khí cùng nhóm chỉ thay đổi tỷ lệ mỗi món trong nhóm, không đổi tỷ lệ nhóm khi các nhóm đủ điều kiện giữ nguyên.
- Trong Unity Play Mode: mở đúng một lần, nhấn liên tục không nhân thưởng, một lần nhấn mở không tự nhặt, vũ khí có thể nhặt và đổi với món đang cầm.
- Đi xa, tắt/bật rương trong lúc mở hoặc đã mở không quay lại và không sinh thêm thưởng.
- Chết rồi tải lại màn khôi phục rương, loại toàn bộ thưởng của lượt cũ và cho phép quay lại; kiểm tra cả trường hợp đang chạy animation.
- Kiểm tra liên kết prefab, collider, input, điểm sinh, hiển thị tỷ lệ và Console trong scene chơi thử.

## Bước tiếp theo

Thực hiện kế hoạch đã lập theo yêu cầu code trực tiếp của người dùng; kiểm tra logic, Unity Play Mode, asset mẫu và liên kết SampleScene trước khi bàn giao.
