# Cân bằng chiến đấu — 18/11/2026

## Thông số đã áp dụng

Trong mỗi ô, chiêu 1 nằm trước dấu `/`, chiêu 2 nằm sau dấu `/`.

| Vũ khí | Sát thương | Tầm | Hồi chiêu (giây) |
| --- | --- | --- | --- |
| Đũa phép mặc định | 1 / 2 | 6 / 4.5 | 0.5 / 2.5 |
| Sách băng — BookGreen | 2 / 3 | 6 / 7 | 0.5 / 2.5 |
| Sách sét — LightningBook | 1 / 2 | 8 / 8 | 0.5 / 2.8 |
| Sách lửa — Firebook | 2 / 3 | Theo prefab (~6.5) / 7 | 0.8 / 3 |
| Sách đá — StoneBook | 3 / 4 | 4.5 / 6 | 0.5 / 3.5 |
| Kiếm lửa — FireSword | 2 / 4 | 1.25 / 1.6 | 0.28 / 3 |
| Kiếm băng — FrostSword | 2 / 3 | 1.15 / 1.4 | 0.24 / 2.5 |

Tầm dùng đơn vị thế giới của Unity:

- Đạn: quãng đường tối đa từ điểm xuất hiện của đạn. Collider của đạn có thể chạm collider mục tiêu trước khi tâm đạn đến mục tiêu.
- Beam: chiều dài từ điểm thả phép. FireballSeal lấy chiều dài từ Position/Scale và biên sprite của prefab đã chỉnh, thay vì trường Range; các beam khác dùng Range như trước. Địa hình và quái đầu tiên chặn beam.
- Triệu hồi: khoảng cách từ người chơi tới tâm quái lúc chọn mục tiêu. Chiêu đã chọn mục tiêu vẫn giữ cách theo dõi mục tiêu hiện có.
- Cận chiến: mép xa nhất của vùng chém so với gốc nhân vật, bằng `Forward Offset + Radius`. Đây mới là các thông số điều khiển tầm chém; `Range` trong WeaponSkill không điều khiển đòn Melee.

Hồi chiêu tính từ lúc bắt đầu thi triển. Với chiêu phép, khoảng cách thực giữa hai lần đánh còn bị giới hạn bởi thời gian thi triển hiện có. Các chiêu thường của sách vẫn giữ animation và thời gian thi triển cũ.

## Mục đích

Sách sét đánh xa và tức thời nhưng sát thương thấp. Sách đá gây sát thương cao ở tầm ngắn và vẫn phải chờ ra đòn. Băng nằm giữa hai nhóm này. Riêng FireballSeal ưu tiên kích thước prefab theo lựa chọn của người dùng: tăng Scale sẽ tăng cả tầm đánh, nên cần đánh giá lại độ khó khi thay đổi kích thước lớn. Kiếm gây sát thương cao hơn để bù rủi ro áp sát; kiếm băng đánh thường nhanh hơn, kiếm lửa có đòn nặng mạnh hơn.

Các chiêu mạnh có thời gian nghỉ đủ để dùng xen kẽ chiêu thường. Không còn chiêu chọn mục tiêu hoặc đạn của các vũ khí trên đi xa tới 50 đơn vị.

Đạn của Mushroom chỉ bay trái/phải theo trục X, giữ độ cao ban đầu. Đạn đá lăn của người chơi vẫn bám địa hình như trước.

Đây là bộ thông số khởi đầu đã chốt, cần chơi thử trên map thực tế để đánh giá độ khó.

## Kiểm tra

```powershell
& 'Tests/Unity/Run-FantasyMonsterVerification.ps1'
& 'Tests/Unity/Run-CombatVerification.ps1' -VerificationMethod 'FantasyShieldVerification.RunBalance'
& 'Tests/Unity/Run-CombatVerification.ps1' -VerificationMethod 'FantasyShieldVerification.Run'
dotnet run --project 'Tests/CombatTests/CombatTests.csproj'
```

Các ca cân bằng kiểm tra sát thương thật, mục tiêu trong/ngoài tầm, hình ảnh beam và việc chiêu mạnh phải chờ hồi trong khi chiêu thường đã dùng lại được.
