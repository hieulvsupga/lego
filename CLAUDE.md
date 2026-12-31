# Brick Build

Game mobile dọc (Unity 6000.3, URP, Input System): lắp mô hình gạch từng viên, chia chặng. Không có bước sửa hay lau bẩn. Trả lời bằng tiếng Việt.

## Chạy
Mở `Assets/Scenes/Main.unity`, Game view dọc (1080x1920), bấm Play. Mất cài đặt URP/scene thì chạy menu `Brick/Thiết lập project`.

## Thêm mẫu mới
1. Thả file `.io` (BrickLink Studio) vào `Assets/Resources/Levels/`. Import xong là mẫu hiện trong menu game.
2. Chọn file `.io`, sửa trong Inspector rồi Apply: `title` (tên hiện), `stages` (tên chặng + `lastStep` = bước cuối theo số in trong PDF hướng dẫn). Bỏ trống `stages` thì tự chia khoảng 50 viên mỗi chặng.
3. Xem Console: viên không có hình khối trong `.io` bị bỏ qua kèm cảnh báo.
4. Cho bot chơi tới hết trước khi coi là xong.

## Code
- `Assets/Editor/IoImport/`: đọc `.io` (zip, không cần PDF). `IoModel` ghép `model.ldr` (tên, màu) với `model2.ldr` (hình khối) theo THỨ TỰ DÒNG; `model.ins` cho số bước. `IoLevelImporter` tính mặt bị che, góc camera và mesh gộp từng chặng. Đổi cách tính thì tăng số version ở `[ScriptedImporter]`.
- `Assets/Scripts/Game.cs`: luật chơi (khay, kéo thả, hút khớp, bước, chặng). `Hud`/`UiKit`: giao diện dựng bằng code. `SaveData`: PlayerPrefs `progress_<tên file>`.
- `Assets/Resources/Shaders/`: viên trong suốt trên khay dùng queue 3100 để vẽ sau nền khay (`BrickMaterials.Get(..., onTray: true)`).
- `Brick.shader`: độ bóng ở hàm `studio` (hai hộp đèn) và `F`; mép vát lấy từ TEXCOORD0 do `MeshTools.EdgeDistances` tính lúc import. Màu gạch ở `LDrawColors.cs`.
- Khớp viên: `Game.Press` (nhấc, ấn, chạm) gọi `Sfx.Snap` + `SnapFx.Impact` (tia, loé, nhún) + `Haptics` (rung Android).
- Xong chặng: `Game.PolishStage` + `SnapFx.Polish` (shader `Gloss`, `Star`; phần khác tối lại bằng `_BrickDim`). Nền êm: `CalmVolume` trong `Sfx.cs`.
- Cảnh cuối (`Cinematic.cs`): chỉ có khi file `.io` đặt `driveFront` (hướng đầu xe) trong Inspector, và chặng cuối phải toàn viên bánh xe. Mốc thời gian trong `Cinematic.cs` và `cinema()` của `Tools/gen_sfx.py` phải giống nhau. Ánh sáng ngày/hoàng hôn: `Mood.cs`.
- Âm thanh: `Assets/Resources/Audio/*.wav`, sinh bằng `python Tools/gen_sfx.py`. Có bản thu thật thì chép đè `snap_0..5.wav`, tiếng chạm chính nên ở khoảng 14 ms; đừng chạy lại script sau đó.
- Độ dễ khi thả: `snapRadius`, `fingerLift` trong `Game.cs`.

## Bot kiểm (chỉ trong Editor, đang Play, gọi qua eval C#)
- `BrickBuild.AutoPlayBot.Launch(-1, 5f, "<thư mục ảnh>", 15)`: kéo từng viên tới hết mẫu; đọc `AutoPlayBot.status`.
- `BrickBuild.UiTestBot.Launch(120, "<thư mục ảnh>")`: nút, chạm, chụm, lưu, lắp lại. GHI ĐÈ tiến độ của mẫu đầu tiên.
- `BrickBuild.SnapShotBot.Launch(108, "<thư mục ảnh>")`: chụp từng khung hình lúc khớp. Cũng ghi đè tiến độ.
- `BrickBuild.FinaleShotBot.Launch(<chặng 0..7>, "<thư mục ảnh>")`: chụp cảnh bóng loáng; chặng cuối thì chụp cả cảnh xe chạy.
- Thư mục ảnh phải có sẵn. Editor không focus thì cần `editor set_auto_tick` và `editor.playmode set_run_in_background`.

## Phim quảng bá (chỉ trong Editor)
`Assets/Scripts/Dev/PromoFilm.cs`: đống gạch (vật lý thật) bung lên, từng viên gắn vào khung, cụm mọc quanh xe rồi khép lại, nối vào `Cinematic`. Mọi thứ là hàm của giây phim nên sửa một chỗ không lệch chỗ khác.
- Sửa: lịch từng cụm ở `win` (Schedule), chỗ và giờ khép cụm ở `MakeModules`, góc máy ở `At`, màu ở `Assets/Editor/Promo/PromoPost.shader`.
- Đang Play, gọi qua eval: `BrickBuild.PromoFilm.Stills("<thư mục>", 540, 960, 8, 12.2f, ...)` chụp thử; `BrickBuild.PromoFilm.Record("<ffmpeg.exe>", "<ra.mp4>", 1080, 1920, 14, 0f, BrickBuild.PromoFilm.Length)` quay đủ (vài phút); đọc `PromoFilm.status`.
- Tiếng: `python Tools/promo_audio.py .cache/promo_events.txt <ra.wav>` (file mốc do PromoFilm tự ghi), rồi ghép bằng ffmpeg. Quay xong phải thoát Play để game chạy lại bình thường.
