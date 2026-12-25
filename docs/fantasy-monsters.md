# Bốn quái Fantasy

Prefab nằm trong `Assets/Enemy/Fantasy/Prefabs`:

| Prefab | Vai trò | Máu | Tốc độ | Hồi đòn |
| --- | --- | ---: | ---: | ---: |
| Goblin | Áp sát nhanh, chém sau động tác chuẩn bị | 4 | 3.6 | 1.2 giây |
| FlyingEye | Bay đuổi theo người chơi, đánh gần | 3 | 2.8 | 1.5 giây |
| Mushroom | Bắn bào tử theo hướng đã ngắm trước | 5 | 1.5 | 2.2 giây |
| Skeleton | Chém gần, định kỳ giơ khiên chặn đòn phía trước | 6 | 1.8 | 1.7 giây |

Đây là thông số khởi đầu để chơi thử, chưa phải kết quả cân bằng sau playtest.

## Đặt vào map

Kéo prefab vào scene. Goblin, Mushroom và Skeleton có gốc ở chân: đặt gốc lên mặt đất. FlyingEye có gốc ở giữa thân: đặt ở độ cao muốn nó tuần tra. Không đặt collider của quái chồng vào địa hình.

Mỗi prefab đã có `Enemy`, `Health`, `EnemyHealthBar`, Animator, Rigidbody2D và collider. Các phép hiện có nhận diện chúng qua `Enemy`. Người chơi cần tag `Player` và component `Health`, như player hiện tại.

Địa hình chặn quái và đạn cần nằm trên layer `Ground` hoặc `Wall` (6 và 7). Các quái đi bộ quay đầu ở mép vực, không tự nhảy qua khoảng trống. FlyingEye bay trực tiếp về phía người chơi và bị địa hình chặn; chưa có tìm đường vòng qua tường.

`MushroomSpore.prefab` là đạn của Mushroom; không dùng nó làm quái đặt trong map.

## Hành vi chiến đấu

- Cả bốn phát hiện người chơi trong bán kính 8 đơn vị khi không bị địa hình che. Khi nhận sát thương, chúng cảnh giác trong 3 giây, kể cả khi người chơi ngoài bán kính phát hiện.
- Mỗi đòn gây 1 sát thương. Thời gian chuẩn bị được khớp với animation. Đánh trúng quái trong lúc chuẩn bị có thể ngắt đòn.
- Bào tử chỉ bay ngang theo trục X, giữ nguyên độ cao lúc bắn, tốc độ 5 và tầm tối đa 12. Đạn không bám mục tiêu, không gây sát thương lên quái khác và biến mất khi chạm địa hình. Mushroom chọn hướng trái/phải lúc bắt đầu đánh; người chơi có thể nhảy để né.
- Skeleton giữ khiên 0.8 giây, nghỉ 2.2 giây trước lần giơ tiếp theo. Khi đang đỡ, nó đứng yên và không tự quay theo người chơi. Đòn đánh từ sau vẫn gây sát thương. Phép vùng nổ ngay trên thân có thể vượt qua khiên. Lời gọi trực tiếp `TakeDamage(amount)` không có hướng nên cũng vượt khiên; các vũ khí hiện có truyền thêm vị trí đòn đánh.
- Quái cũ giữ chế độ phát hiện theo hướng và cận chiến mặc định. Các tùy chọn mới chỉ được bật trong bốn prefab Fantasy.

## Chỉnh thông số

Trong Inspector của prefab:

- `Health / Max Health`: máu.
- `Enemy / Movement`: tốc độ, chế độ bay.
- `Enemy / Detection`: tầm phát hiện và phát hiện mọi hướng.
- `Enemy / Attack`: tầm đánh tính thêm từ collider thân, sai lệch độ cao, thời gian ra đòn, thời lượng animation, hồi chiêu, sát thương.
- `Enemy / Ranged Attack`: prefab đạn; để trống là đánh gần.
- `Enemy / Shield`: bật khiên, thời gian giữ và nghỉ.

Không chỉnh `Attack Windup` lớn hơn `Attack Duration`. Hồi đòn được tính từ lúc bắt đầu đánh; quái luôn đợi animation hiện tại kết thúc trước khi đánh tiếp.

Các ảnh trong `Fantasy/Art` là bản sao được cắt theo ô 150 × 150, dùng chung pivot giữa các frame để thân không lệch khi đánh. Bộ ảnh gốc trong `Monsters_Creatures_Fantasy` được giữ nguyên.

Menu `Tools > Enemy > Create Fantasy Monster Prefabs` tạo các prefab còn thiếu và giữ nguyên các prefab đã có, tránh ghi đè thông số bạn đã chỉnh. Menu này không đặt quái vào scene.

## Kiểm tra

```powershell
& 'Tests/Unity/Run-FantasyMonsterVerification.ps1'
& 'Tests/Unity/Run-EnemyDeathVerification.ps1'
& 'Tests/Unity/Run-CombatVerification.ps1' -VerificationMethod 'FantasyShieldVerification.Run'
dotnet run --project 'Tests/CombatTests/CombatTests.csproj'
```

Các kiểm tra Unity chạy trong bản sao tạm dưới `Temp`, không chỉnh scene chính.
