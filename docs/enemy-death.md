# Animation chết của Enemy

1. Tạo animation chết từ các sprite của bạn, tắt **Loop Time** trên clip.
2. Trong Animator Controller đang gắn cho Enemy, thêm state ở **Base Layer**, gắn clip chết vào ô **Motion** và đặt tên state là `Enemy_Death`.
3. Chọn Enemy hoặc prefab của Enemy. Trong component **Enemy > Death**:
   - **Death Animation State**: tên state vừa tạo; mặc định `Enemy_Death`. Nếu bạn đặt tên khác, nhập đúng tên đó ở đây.
   - **Death Duration**: số giây từ lúc hết máu đến lúc Enemy biến mất. Đặt bằng hoặc lớn hơn thời lượng clip để animation chạy hết; ví dụ clip 12 frame ở 12 FPS thì đặt `1` giây.
4. Không cần tạo transition từ Walk/Attack sang Death: code phát trực tiếp state chết. Không thêm transition rời khỏi Death để tránh chạy lại animation sống trong lúc chờ biến mất.

Khi hết máu, Enemy dừng AI, vật lý, va chạm và không gây thêm sát thương. Animator tiếp tục chạy animation chết, sau đó toàn bộ Enemy bị xóa. Thời gian này dùng thời gian trong game nên sẽ tạm dừng khi game pause bằng `Time.timeScale = 0`.

Nếu chưa có state chết hoặc chưa gắn Animator Controller, Enemy vẫn bị xóa sau **Death Duration**, nhưng không có animation chết. Đặt thời gian `0` để biến mất ngay.

Kiểm tra tự động: chạy `Tests/Unity/Run-EnemyDeathVerification.ps1` bằng PowerShell. Bài kiểm tra sử dụng dự án Unity riêng trong `Temp`, không thay đổi scene đang mở.
