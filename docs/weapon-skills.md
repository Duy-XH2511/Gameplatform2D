# Hai chiêu cho mỗi vũ khí

## Điều khiển

- Chuột trái: chiêu 1 (`Player/Attack`).
- Chuột phải: chiêu 2 (`Player/SecondaryAttack`).
- E: tương tác / nhặt vũ khí như trước.

Mỗi chiêu có hồi chiêu riêng. Với chiêu phép, nhấn chiêu khác trong lúc thi triển sẽ bị bỏ qua. Với cận chiến, một lần bấm sớm được giữ tối đa 0.15 giây để nối đòn khi sẵn sàng. Đổi vũ khí không xóa hồi chiêu của vũ khí cũ.

## Vũ khí đã cấu hình

Kích thước hiển thị của Firebook, StoneBook và LightningBook đã được căn lại theo nhân vật trong New map. Vòng thi triển chiêu thường cao tối đa khoảng 1.65 đơn vị; cột lửa/sét cao 3.6, hai tường đá có khung hình tối đa 3.4 × 2.6. Cầu đá thu về đường kính hình ảnh tối đa 0.65, hiệu ứng va chạm/vỡ đá tối đa 0.9. Thời gian thi triển, hồi chiêu và sát thương được giữ nguyên. FireballSeal lấy tầm theo prefab, hiện khoảng 6.5 đơn vị sau khi thu kích thước.

| Prefab | Chiêu 1 | Chiêu 2 |
| --- | --- | --- |
| LightningBook | Lightning Beam: 1 sát thương, tầm 8 | 18, hồi 2.8 giây |
| BookGreen | Ice Bolt: 2 sát thương, tầm 6 | 17, hồi 2.5 giây |
| Firebook | Fireball: beam 2 sát thương, tầm theo prefab, hồi 0.8 giây | 17, hồi 3 giây |
| StoneBook | Rolling Stone: 3 sát thương, tầm bay 4.5 | 16, hồi 3.5 giây |
| WeaponPickup | Arcane Bolt: 1 sát thương, tầm bay 6 | Arcane Strike: 2 sát thương, tầm 4.5, hồi 2.5 giây |
| FireSword | Quick Slash: 2 sát thương, tầm 1.25 | Heavy Slash: 4 sát thương, tầm 1.6, hồi 3 giây |
| FrostSword | Quick Slash: 2 sát thương, tầm 1.15 | Heavy Slash: 3 sát thương, tầm 1.4, hồi 2.5 giây |

Chi tiết cách đo tầm và vai trò từng vũ khí nằm trong [combat-balance.md](combat-balance.md).

Cả hai chiêu của bốn sách bật `Lock Movement` trong suốt `Cast Duration`. Player giữ hướng thi triển và bỏ qua nhảy, dash. Trên mặt đất, Player dừng di chuyển ngang. Trên không, Player đứng yên và tạm ngừng chịu trọng lực cho đến khi chiêu kết thúc hoặc bị hủy.

FireballSeal dùng `Use Effect Prefab Transform`. Position của prefab là độ lệch tương đối với điểm thả phép; Scale và Rotation được giữ khi tạo hiệu ứng. Game lật hiệu ứng theo hướng bắn và thu ngắn khi gặp vật cản hoặc quái đầu tiên. Tầm sát thương được đo từ biên sprite trong prefab lúc thả phép, gồm cả độ lệch và Scale, nên sửa prefab sẽ có tác dụng ở lần dùng tiếp theo. Với cách này, `Primary Skill / Range` và `Effect Prefab Scale` không quyết định chiều dài FireballSeal nữa. Các chiêu khác vẫn dùng cách cũ.

Chiêu triệu hồi chọn địch còn sống gần nhân vật nhất trong tầm, kể cả phía sau. `Follow Target Until Impact` quyết định bám mục tiêu hay giữ vị trí ban đầu; `Show Warning` điều khiển vòng báo. Với chiêu giữ vị trí, địch chạy ra khỏi vùng trước khi va chạm sẽ né được. Không có địch trong tầm thì không dùng chiêu và không mất hồi chiêu.

## Chỉnh trong Inspector

Chọn prefab vũ khí, mở component **Weapon → Primary Skill / Secondary Skill**:

- `Kind`: `Projectile` (đạn), `Summon` (triệu hồi), hoặc `Melee` (cận chiến).
- `Cooldown`: hồi chiêu riêng của slot.
- `Cast Duration`: thời gian khóa thi triển; luôn được giữ ít nhất bằng `Windup`.
- `Windup`: thời gian chờ trước khi thả đạn / thả phép / đánh cận chiến.
- `Damage`, `Animation Name`: sát thương và tên state Animator cho chiêu này.
- `Projectile Prefab`: đạn của chiêu; chiêu 1 có thể dùng `Spell Prefab` sẵn có trên Weapon.
- `Range`: tầm tìm địch của Summon.
- `Radius`: bán kính sát thương của Summon; với Melee, điều chỉnh vùng đánh phía trước (rộng `2 × Radius`, cao `1.6 × Radius`).
- `Active Duration`: khoảng gây sát thương của Melee sau `Windup`; mỗi địch chỉ trúng một lần trong một nhát.
- `Forward Offset`: khoảng cách vùng đánh Melee phía trước nhân vật; đặt 0 cho đòn đánh quanh người.
- `Effect Sprite / Color / Size / Rotation`: hình và màu phép triệu hồi. Có thể thay sprite hiện tại bằng art riêng.
- `Effect Prefab`: prefab hiệu ứng có Animator. Prefab được ưu tiên khi có cả `Effect Prefab` và `Effect Sprite`.
- `Effect Prefab Scale`: hệ số chiều rộng và chiều cao của prefab hiệu ứng, tính quanh pivot. Với StoneBook, chiêu 1 chỉnh vòng phép và chiêu 2 chỉnh cả hoạt ảnh hai vòng và hai tường đá. `Effect Size / Rotation` áp dụng cho sprite tĩnh.
- `Use Effect Prefab Transform`: dùng nguyên vị trí tương đối, góc xoay và tỉ lệ của prefab. Với beam, tầm đánh lấy theo biên sprite của prefab; bỏ qua `Range` và `Effect Prefab Scale`. FireballSeal đã bật tùy chọn này.
- `Use Skill Range For Projectile`: dùng `Range` của chiêu làm quãng đường đạn. StoneBook bật tùy chọn này cho cầu đá. Ở chiêu triệu hồi, `Range` là tầm chọn quái và `Radius` là bán kính gây sát thương.
- `Effect Duration`: thời gian hiển thị sau khi gây sát thương. Tổng thời gian hiển thị là thời gian chờ va chạm cộng với giá trị này.
- `Summon Motion`: chọn `Falling` cho phép rơi (mặc định để giữ các chiêu cũ), hoặc `Stationary` để phát animation ngay tại mục tiêu, không di chuyển toàn bộ hiệu ứng.
- `Follow Target Until Impact`: bám con quái đã chọn cho đến khi gây sát thương, rồi giữ nguyên vị trí va chạm.
- `Snap Visual To Ground`: dò mặt đất bên dưới mục tiêu để đặt chân hiệu ứng. Tâm sát thương vẫn ở vị trí mục tiêu. Nếu không có đất trong 20 đơn vị, đặt hình ảnh tại tâm sát thương.
- `Ground Layers`: các layer nền đất được phép bám khi bật `Snap Visual To Ground`.
- `Show Warning`: bật/tắt vòng báo do code vẽ, không thay đổi vòng sáng có sẵn trong ảnh PNG.
- `Impact Delay`: với `Stationary`, số giây từ lúc hiệu ứng được thả đến frame gây sát thương. Có thể đặt `0` để đánh ngay. Không bao gồm `Windup`.
- `Drop Height / Fall Duration`: chỉ áp dụng cho `Falling`; độ cao và thời gian rơi sau khi thả phép.

### Vòng sét của LightningBook

Chiêu 1 đặt vòng elip đứng tại điểm thả phép. Sau 0,2 giây tụ điện, tia ngang xuất hiện trong tầm 8 và gây 1 sát thương một lần cho quái đầu tiên trên đường tia. Tường và nền chặn sát thương. Tia giữ vị trí và hướng lúc thả phép; chiều ngang hình ảnh được khớp với tầm sát thương.

Chiêu 2 của LightningBook dùng prefab `LightningSeal`. Vòng ma pháp elip tụ điện phía trên điểm ngắm rồi phóng tia sét xuống.

Spritesheet `Effects/LightningSeal.png` có 84 frame nền trong suốt, 240 × 336 px mỗi frame, lọc Point và 60 pixels/unit. Clip `Animations/LightningSeal.anim` phát một lần ở 30 fps, dài 2,8 giây.

Chiêu 2 bám quái đã chọn trong lúc tụ điện và dò mặt đất bên dưới nó. Ở frame 27, sau 0,9 giây kể từ lúc thả phép, đầu tia sét chạm đất và chiêu gây sát thương quanh vị trí hiện tại của quái. Hiệu ứng tan tại điểm va chạm. Giấy phép MIT của pixelfx nằm trong thư mục `Effects/CotLoiBlue`.

Với prefab hiệu ứng có sẵn `SpellProjectile`, Rigidbody2D hoặc Collider2D, bản sao triệu hồi tự tắt phần đạn và vật lý. Sát thương vẫn lấy từ `Secondary Skill → Damage` và chỉ gây một lần tại thời điểm va chạm. Prefab gốc không bị sửa.

Vũ khí cận chiến đặt cả hai slot thành `Melee` và để các prefab đạn trống. Vũ khí vẫn nhặt được và có thể cho vào bảng phần thưởng rương.

Đòn Melee giữ nguyên trạng thái chạy/nhảy, không giảm tốc độ di chuyển. Vùng chém và vệt chém bám theo vị trí và hướng hiện tại của nhân vật. Có thể bấm sớm tối đa 0.15 giây để nối nhát tiếp theo; lệnh quá sớm sẽ hết hạn. Dash, đổi/thả vũ khí, vô hiệu hóa hoặc chết sẽ hủy nhát chém. Địa hình ở layer Ground/Wall chặn sát thương cận chiến.

Hai kiếm mẫu nằm trong `Assets/Weapons/Melee` và được đặt riêng trong SampleScene. Rương hiện chỉ quay ba sách Firebook, StoneBook và LightningBook. Dùng menu `Tools → Weapons → Add Sample Swords Near Player` để thêm kiếm vào scene khác. Xem `docs/melee-weapons.md` để chỉnh bản thử.

Đổi/thả vũ khí, tắt Player/Weapon hoặc chết trước khi thả phép sẽ hủy chiêu đang niệm và vòng báo. Phép đã được thả sẽ tiếp tục rơi và gây sát thương, kể cả sau khi đổi vũ khí.

Khi tạo scene hoặc Player prefab khác, nối action `SecondaryAttack` với callback `Player.OnSecondaryAttack` trong PlayerInput nếu dùng Invoke Unity Events. SampleScene đã được nối sẵn.

## Kiểm tra

```powershell
dotnet run --project Tests/CombatTests/CombatTests.csproj
& Tests/Unity/Run-CombatVerification.ps1
# Chỉ kiểm tra kỹ năng, không phụ thuộc vị trí rương/kiếm mẫu trong scene:
& Tests/Unity/Run-CombatVerification.ps1 -VerificationMethod CombatIntegrationVerification.RunSkills
```

Unity verification chạy trong bản sao `Temp/CombatVerification`, không mở lại scene đang làm việc.
