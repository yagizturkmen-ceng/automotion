# Araç görselleri

Özgün araç çizimleri aynen korunarak vektöre çevrilir ve 2 kat çözünürlükte yeniden dışa aktarılır.

1. `trace.py`  - özgün PNG'lerdeki arka plan halesini temizler, vektörleştirir (vtracer), SVG ve 2x PNG üretir.
2. `wheels.py` - her görselde lastik çemberini ölçer (Hough), aks çiftlerine ortak yarıçap/zemin uygular, `wheels.json` yazar.
3. `layers.py` - her tekerleği ayrı `<ad>_w<i>.png` olarak keser; tekerleğin önünde kalan parçaları
   (egzoz, çatal, çamurluk) `<ad>_fg.png` ön katmanına ayırır, tekerlek görselinde altlarında kalan yeri
   radyal medyanla doldurur. Böylece uygulamada tekerlek dönerken bu parçalar onunla birlikte dönmez.

Gerekenler: `pip install vtracer opencv-python-headless pillow numpy`, `rsvg-convert`.
SVG çıktıları Figma'ya sürükle-bırak ile düzenlenebilir vektör olarak aktarılabilir.
`wheels.json` değerleri `Models/VehicleVisuals.cs` içindeki `WheelSpec` değerleriyle aynıdır.

## 4K dışa aktarım
Görseller uzun kenarı 3840 piksel olacak şekilde dışa aktarılır (tekerlek ve ön katmanlar gövdeyle aynı oranda).

- Özgün çizimi ilk sürümde (`f051576`) bulunan 16 araç: özgün PNG `trace.py` içindeki `clean()` ile kenar halesinden
  temizlenir, Real-ESRGAN x4plus ile iki geçişte (4x, ardından 3840 hedefe) büyütülür. Vektör kopyadan büyütmek
  izleme bulanıklığını da büyüttüğü için özgün çizim kullanılır.
- Elle boyanmış 6 araç (pikap, ambulans, itfaiye, mobil vinç, karavan, kepçe) bugünkü PNG'den aynı modelle büyütülür.
- Büyütmeden önce şeffaf piksellerin rengi kenardan doldurulur; kayıtta şeffaf piksellerin rengi sıfırlanır.
- Tekerlek görselleri: gövdeyle örtüşen kısım yeni gövdeden kesilir, gövde altında kalıp doldurulmuş kısım büyütülür.
- Kontrol: 4K görsel eski boyuta küçültülüp eskisiyle hizası ve rengi karşılaştırılır.
