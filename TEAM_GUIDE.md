# Hướng Dẫn Làm Việc Nhóm — Endless Battle (Unity 6)

Chào mừng bạn tham gia dự án **Endless Battle**! Đọc kỹ hướng dẫn ngắn gọn này để cài đặt trong 5 phút và tránh 100% lỗi xung đột Unity khi làm việc chung.

---

## 1. Phần Mềm Cần Cài Đặt (Bắt Buộc Khớp Phiên Bản)

1. **Unity Hub** + **Unity Editor phiên bản `6000.6.0f1`** *(phải cài đúng phiên bản này để không bị lệch định dạng Scene/Prefab)*.
2. **Git** ([git-scm.com](https://git-scm.com)) — khi cài nhớ giữ mặc định có **Git LFS**.
3. *(Khuyên dùng nếu ngại gõ lệnh)* **GitHub Desktop** ([desktop.github.com](https://desktop.github.com)) — bấm nút kéo/đẩy code cực dễ.

---

## 2. Tải Dự Án Về Máy Lần Đầu (Clone)

### Cách A — Dùng GitHub Desktop (Dễ nhất)
1. Mở **GitHub Desktop** → Đăng nhập tài khoản GitHub đã được mời vào dự án.
2. Chọn **File → Clone Repository** → chọn repo `QuangDuy-dev/endless-battle-unity` → chọn thư mục lưu (VD: `D:\UNITY\endless-battle`).
3. Bấm **Clone** và đợi tải xong.

### Cách B — Dùng Terminal / PowerShell
```powershell
git lfs install
git clone https://github.com/QuangDuy-dev/endless-battle-unity.git
```

### Mở trong Unity Hub
1. Mở **Unity Hub** → **Add → Add project from disk** → chọn thư mục vừa clone.
2. Chọn mở bằng **Unity `6000.6.0f1`**.
3. Lần đầu mở Unity sẽ tự tạo thư mục `Library/` mất khoảng 1–2 phút. Sau đó mở `Assets/Scenes/MainMenu.unity` và bấm **Play** là chạy ngay!

---

## 3. Quy Trình Làm Việc Hằng Ngày (4 Bước Chống Xung Đột)

Mỗi lần bắt đầu ngồi làm việc:

1. **Bước 1 — Kéo bản mới nhất (`Pull`):**
   - Trước khi sửa bất cứ thứ gì, luôn **Pull** nhánh `main` về trước (`git pull origin main` hoặc bấm **Fetch / Pull origin** trên GitHub Desktop).
2. **Bước 2 — Tạo nhánh riêng cho việc của bạn (`Branch`):**
   - Không sửa trực tiếp trên `main`. Tạo 1 nhánh mới đặt tên theo công việc:
     - Ví dụ: `feat/new-weapons`, `art/ui-icons`, `fix/boss-balance`
   - Lệnh: `git checkout -b feat/ten-tinh-nang`
3. **Bước 3 — Làm việc & Commit gọn gàng:**
   - **QUAN TRỌNG:** Luôn commit **cả file `.meta` đi kèm** khi thêm/xóa/đổi tên ảnh, script, prefab hoặc asset! (Thiếu `.meta` sẽ làm máy người khác bị lỗi *Missing Script / Missing Sprite*).
   - Ghi nội dung commit rõ ràng (VD: `feat: thêm vũ khí Trượng Phượng Hoàng`).
4. **Bước 4 — Đẩy lên (`Push`) & Tạo Pull Request:**
   - Đẩy nhánh của bạn lên GitHub (`git push -u origin feat/ten-tinh-nang`).
   - Nhắn nhóm kiểm tra rồi **Merge vào `main`**.

---

## 4. 3 Luật Vàng Khi Làm Chung Dự Án Unity

1. **KHÔNG 2 người cùng sửa chung 1 file `.unity` (Scene) cùng lúc:**
   - File Scene (`MainMenu.unity`, `Gameplay.unity`) rất khó gộp tự động. Trước khi sửa Scene, nhắn nhóm 1 câu: *"Mình đang giữ `Gameplay.unity` nhé"*.
2. **Cách tạo Vũ khí / Kỹ năng mới (Không cần đụng code C#):**
   - Toàn bộ vũ khí dùng chung hệ thống **Data-Driven ScriptableObject** trong `Assets/Resources/GameData/`:
     - Tạo **`VisualAudioBindingSO`**: Kéo thả trực tiếp Prefab PixelFX (`Assets/Prefabs/VFX/`) + chọn điểm neo (`StartAnchor → EndAnchor`) + bật `isChanneledVfx` nếu là chiêu duy trì (như tia Laser 5s).
     - Tạo **`SkillDefinitionSO`**: Kéo thả `TargetFilter` (`SlotRuleFilterSO`), `DeliveryMethod`, `Impacts`, `VisualAudioBinding`.
     - Tạo **`EquipmentDataSO`**: Gắn icon + chỉ số + kéo thả `SkillDefinitionSO` vừa tạo.
   - Cả **Hero** lẫn **Enemy** đều dùng chung 100% hệ thống này (VFX tự đảo chiều khi quái dùng!).
3. **Chỉnh nhanh cảm giác đánh (Live Tuning):**
   - Mở `Assets/Resources/GameData/GameFeelConfig.asset` để chỉnh nóng Hit-stop, độ rung Camera, lực giật lùi và âm lượng ngay trong Play Mode mà không cần sửa code.

---

## 5. Xử Lý Nhanh Các Lỗi Hay Gặp

- **Ảnh hoặc chữ bị ô trắng / Missing Sprite:** Chạy `git lfs pull` trong thư mục dự án rồi quay lại Unity bấm `Ctrl + R` (Refresh).
- **Mở lên thấy màn hình ngang thay vì dọc `9:16`:** Trong tab **Game** của Unity Editor, đổi dropdown góc trái trên từ `Free Aspect` sang **`1080x1920 Portrait`** (hoặc `Full HD Portrait`).
- **Tạo mới hoặc reset lại toàn bộ dữ liệu mẫu / Prefab / Scene:** Trên thanh menu trên cùng của Unity chọn **`EndlessBattle → Seed All Game Data`** hoặc **`Build UI Prefabs`**.
