# Araç paketi biçimi

Oyuncular kendi araçlarını tek bir klasör ya da `.zip` olarak paylaşır. Oyunda **Araç Paketi Ekle** düğmesiyle `pack.json` dosyası ya da `.zip` seçilir; paket doğrulanır, `%AppData%\AutoMotion\VehiclePacks\<id>` altına kopyalanır ve araç ekrana çıkar. Kayıtlı oyunlarda araç `pack_<id>` markasıyla saklanır; paket silinirse araç türünün yerleşik çizimine döner.

## Klasör

```
kirmizi-van/
  pack.json
  body.png        gövde (arka planı saydam, sıkı kırpılmış)
  body_w0.png     isteğe bağlı: tekerlek görselleri (ya hepsi ya hiçbiri)
  body_w1.png
  body_fg.png     isteğe bağlı: tekerleğin önünde kalan sabit parça
```

Yalnızca `pack.json` ve onun adını verdiği PNG dosyaları kurulur; klasördeki diğer dosyalar kopyalanmaz.

## pack.json

```json
{
  "format": 1,
  "id": "kirmizi-van",
  "name": "Kırmızı Van",
  "author": "Yağız",
  "version": "1.0",
  "type": "car",
  "image": "body.png",
  "foreground": "body_fg.png",
  "wheels": [
    { "x": 0.21, "y": 0.78, "r": 0.17, "scaleX": 1.0, "image": "body_w0.png" },
    { "x": 0.80, "y": 0.78, "r": 0.17, "scaleX": 1.0, "image": "body_w1.png" }
  ],
  "lengthMetres": 5.2,
  "heightMetres": 2.1
}
```

| Alan | Kural |
|---|---|
| `format` | Şimdilik `1` |
| `id` | Küçük harf, rakam, tire; 2-40 karakter. Aynı kimlikle yeniden kurmak paketi günceller |
| `name` | 1-40 karakter |
| `type` | `car`, `truck`, `bus`, `motorcycle`, `tractor` |
| `image`, `foreground`, `wheels[].image` | Paket klasöründeki düz PNG adı; en fazla 4 MB ve 4096 piksel |
| `wheels` | 1-6 tekerlek. `x`, `y`: görsel genişlik/yüksekliğine göre merkez (0-1), `r`: yarıçap (0-0,5), `scaleX`: yatay basıklık (0,3-1,5, varsayılan 1) |
| `lengthMetres`, `heightMetres` | İsteğe bağlı, ikisi birlikte. Verilirse araç gerçek boyuna yakın çizilir |

## Steam Atölyesi

Atölye öğesinin içeriği aynı paket klasörüdür. Kod hazır ama kapalı: `SteamService.AppId` gerçek App ID ile değiştirilip iş ortağı panelinde Atölye açılınca:

- Abone olunan öğeler `steamapps/workshop/content/<AppId>/` altından açılışta yüklenir (yerel paket aynı kimlikteyse yerel olan kazanır).
- `WorkshopService.Publish` kurulu bir paketi yükler ya da günceller. Steam, oyuncunun Atölye sözleşmesini kabul etmesini isterse sonuçta `NeedsLegalAgreement` döner; sözleşmeyi oyuncu kendisi kabul eder.
- Yükleme düğmesi henüz arayüzde yok; App ID gelince eklenecek.
