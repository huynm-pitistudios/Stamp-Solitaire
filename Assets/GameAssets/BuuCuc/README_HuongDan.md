# Bưu Cục Xếp Bài – bộ asset cho Unity

Game gốc (file HTML) **không có file ảnh/âm thanh nào**: toàn bộ hình là CSS, SVG nhân vật và emoji. Vì vậy bộ này được dựng lại từ đúng mã nguồn đó (màu, kích thước, bo góc, đổ bóng giống bản HTML).

## Cách import
1. Thư mục này nằm ở `Assets/GameAssets/BuuCuc/`. Scene prototype: `Scenes/BuuCucPrototype.unity`.
2. Script `Editor/BuuCucImportSettings.cs` tự đặt mọi ảnh trong `Art/` thành Sprite, tắt mipmap, và cắt sẵn 9-slice cho nút/panel/biển. Nếu ảnh đã import trước khi có script: chọn thư mục `Art` → chuột phải → **Reimport**.
3. Font: `Fonts/` → chuột phải → *Create > TextMeshPro > Font Asset* (Window > TextMeshPro > Font Asset Creator, chọn Atlas 2048, Character Set *Unicode Range* `20-7E,A0-17F,1EA0-1EF9`).

## Nội dung
| Thư mục | Gồm |
|---|---|
| `Art/Characters` | 6 nhân vật (bưu tá, bà cụ, mèo, thợ, cô bé, đầu bếp): PNG 512×512 nền trong + SVG gốc |
| `Art/Cards` | mặt sau lá bài, ô trống, mặt trước cho 8 chủ đề × 2 kiểu (chữ / hình), đều là khung trống – chữ hoặc emoji đặt đè bằng TMP/Image |
| `Art/Emoji` | 48 emoji từ vựng (`<chude>_<tu>.png`) + 8 icon chủ đề (`topic_*.png`), 256×256 |
| `Art/Icons` | emoji UI (📮⚙️💡📖🖼️⭐🎉✉️) + icon vẽ lại cho ↶ ↻ ✓ (màu trắng) |
| `Art/UI` | nút tròn xanh/vàng/cam (kèm bản pressed), nút rộng xanh lá/hổ phách, biển quầy 8 chủ đề + done + empty, huy hiệu đỏ/nâu, ô lượt, thanh tiến độ, panel popup, toast |
| `Art/Background` | sàn gỗ (tile + full), tường, quầy |
| `Fonts` | Fredoka Medium/Bold (Latin) và Nunito Bold (có tiếng Việt) |
| `Data` | `topics_and_characters.json` (toàn bộ từ vựng, nghĩa, định nghĩa, đường dẫn sprite), `game_config.json` (vị trí, kích thước, luật chơi, bảng màu) |
| `Scripts` | `GameDataModels.cs` – class để đọc JSON bằng `JsonUtility` |

## Lưu ý quan trọng
- **Font tiếng Việt:** Fredoka *không có* ký tự tiếng Việt (Ư, Ợ, ạ, ủ…). Bản HTML đã tự rơi về font hệ thống. Trong Unity hãy tạo TMP Font Asset từ Fredoka rồi thêm `Nunito-Bold-VietnameseFallback` vào *Fallback Font Asset List*, nếu không chữ "MÀN", "LƯỢT", "Thêm 15 lượt"… sẽ ra ô vuông.
- **Bóng mờ** (`box-shadow` có blur) không được nướng vào ảnh; chỉ giữ phần bóng cứng dưới nút/biển. Muốn bóng mềm cho lá bài đang kéo, thêm component `Shadow`/`Outline` trong Unity.
- **Màu viền/nền theo chủ đề** nằm ở trường `hue` (HSL) trong JSON nếu bạn muốn tô màu bằng code.
- **Bản quyền:** emoji là **Twemoji (CC-BY 4.0)** – cần ghi công, xem `LICENSES/Twemoji-attribution.txt`. Fredoka và Nunito theo SIL OFL (dùng thương mại được).
- Ký hiệu ↶ ↻ ✓ trong HTML là ký tự chữ nên mình vẽ lại thành icon trắng; nút 62×62 dùng chung một sprite, đặt `Image Type = Sliced` để co giãn không méo.
