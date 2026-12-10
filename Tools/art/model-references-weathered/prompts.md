# CarsGame · кузова и вагон со следами износа

Для генерации по изображениям загрузите четыре отдельных PNG из одной строки. Лево и право указаны по ходу движения. У вагона перед — торец со стороны локомотива. Если интерфейс подписывает ракурсы, сопоставьте их по именам. Для генерации по тексту скопируйте один английский блок для нужного объекта.

В API Tripo укажите имена ракурсов или передайте файлы в порядке `front → left → back → right`. В Meshy 7.1 первым передайте `front`, остальные три можно добавить в любом порядке. [Tripo Multiview](https://developers.tripo3d.ai/en/docs/generation-multiview-to-model/standard) · [Meshy Multi-Image](https://docs.meshy.ai/en/api/multi-image-to-3d)

[Посмотреть все 16 ракурсов на одном листе](overview.jpg)

| Объект | Спереди | Слева | Справа | Сзади |
| --- | --- | --- | --- | --- |
| Страж | [front](warden/front.png) | [left](warden/left.png) | [right](warden/right.png) | [back](warden/back.png) |
| Дюна | [front](dune/front.png) | [left](dune/left.png) | [right](dune/right.png) | [back](dune/back.png) |
| Баха | [front](baja/front.png) | [left](baja/left.png) | [right](baja/right.png) | [back](baja/back.png) |
| Вагон с кубком | [front](trophy_flatcar/front.png) | [left](trophy_flatcar/left.png) | [right](trophy_flatcar/right.png) | [back](trophy_flatcar/back.png) |

## Страж · броневик 6×6

**Tripo**

```text
One low-poly 6x6 armored racing truck, 4.8 by 2.2 m. Six equal tires on three evenly spaced axles, one arch per wheel. Terracotta wedge nose, split windshield, stepped cab, graphite bumper hoop, cream lamps and twin rear doors. Empty round roof mount, short aerial at right rear. Three staggered silver gouges cut the vehicle's LEFT FRONT arch and trail back into the lower armor. On the RIGHT side a greasy streak runs down the rear panel seam. Dry brown clay caught in the tire lugs and behind arches. Old paint survives on the broad upper panels. No weapon, tracks, text or scenery.
```

**Meshy**

```text
Stocky low-poly 6x6 racing truck, 4.8 m long, 2.2 m wide. Three angular wheel arches and three tires per flank. Terracotta armor, divided dark windshield, hoop bumper, twin rear doors, empty roof mount and right-rear aerial. On the LEFT front fender, three tapered scrapes expose dull silver through chipped cream paint and run backward along the lower armor. At the RIGHT rear, dark grease seeps down a vertical seam. Dry clay clings to tread blocks and lower arch corners. Worn graphite bumper ends, broad areas of original paint. Cream headlights, red tail lamps. Isolate on white.
```

## Дюна · открытый багги

**Tripo**

```text
Open two-seat sand-rail buggy, 3.7 by 1.9 m. Four exposed off-road tires, one extra upright spare centered at the tail with its hub facing back. Graphite tube cage with a broad X behind the seats. Two round lamps on a short ochre wedge nose, muted teal half-doors. A long diagonal scratch exposes silver across the LEFT teal door. A sandy clay splash fans backward across the lower RIGHT door from the front wheel. Dust packed between tread blocks, a rubbed arc on the spare hub and chipped paint on lower tubes. Daylight through the cage, matte low-poly colors. No windshield, cargo bed, driver or scenery.
```

**Meshy**

```text
Lightweight low-poly buggy with an open tubular two-seat cockpit, rear X brace, ochre pointed nose, two round lamps and muted teal half-doors. Footprint 3.7 by 1.9 m. Four running wheels and one upright spare, hub facing the rear camera. Cut one long bare-metal diagonal scrape across the vehicle's LEFT half-door. On the RIGHT flank throw a broad fan of sandy clay back from the front tire. Pack fine ochre dirt into treads and recesses. Leave one wiped arc on the dirty spare hub. Keep white gaps between the cage rails, graphite frame and visible original paint. No driver or ground.
```

## Баха · гоночный пикап

**Tripo**

```text
Low-poly desert trophy pickup, 4.3 by 2.05 m. Short enclosed single-row cab, long open bed, low sides and solid tailgate. Strap one spare flat in the bed, hub up. Bed roll hoop, four amber roof lights, four chunky tires and high clearance. Oxblood paint, one cream diagonal stripe per flank. Two long horizontal fence scratches cross the RIGHT bedside and turn around the right edge of the tailgate. On the LEFT, a fan of dried red mud starts behind the front wheel and streaks the lower door. Earth packed in lugs and around springs. Keep cream stripes readable. No camper shell, exterior spare or logos.
```

**Meshy**

```text
Single-cab rally pickup on four off-road tires, 4.3 by 2.05 m. Broad fenders, short cab, long open bed, one horizontal spare held by straps, roll hoop behind cab and four amber roof lamps. Oxblood with a bold cream diagonal stripe on both sides. A pair of horizontal silver gouges runs across the RIGHT bedside, clips the stripe and wraps around the tailgate's right edge. Dried red mud fans backward behind the LEFT front wheel across the sill. Clay in tire treads, springs and fender lips, visible red paint above. Matte low-poly panels, gray trim, no lettering or scene.
```

## Последний перегон · хвостовой вагон с кубком

**Tripo**

```text
Unpowered low-poly rail flatcar, 15.8 by 4.6 m before the ramp. Timber deck on a rust-red frame, six solid rail wheels on three axles. Gold two-handled cup on a dark plinth near the forward end. ONE deployed ramp on the RIGHT long edge behind the midpoint, extending sideways. Two unequal tire-wear tracks cross the ramp from its lip toward the deck, scuffing the yellow edge paint. On the LEFT beam near the forward axle, a single rubbed patch exposes steel. Rust drips below scattered rivets, grease in wheel hubs, dark worn wood at the edges. Keep cup gold and legible. No rails, engine or scenery.
```

**Meshy**

```text
One long low-poly timber-deck flatcar, 15.8 by 4.6 m, with a rusty steel frame and three rail wheels per side. Gold trophy on a dark plinth near the forward end, two red tail markers. Exactly one deployed RIGHT-side boarding ramp behind mid-length. It projects left in the front view and right in the rear view. Add two unequal worn tire paths running up the ramp, chipped yellow edges and a polished outer corner. LEFT frame beam has an exposed-steel patch near the forward axle. Rust trails below a few rivets, greasy hubs, darkened timber ends. Retain the cup's bright gold silhouette. No track, base or cargo.
```

## Подготовка к Unity

Царапины, ржавчина и грязь задают внешний вид поверхности. При переносе в игру крупные следы можно передать пятнами вершинного цвета. У всех четырёх видов одного объекта совмещайте повреждения на стыках панелей.

На референсах машины показаны в сборе. В игре колёса, турель и элементы обвеса устанавливаются отдельно. При импорте кузова совместите арки со штатными осями и оставьте по одному экземпляру каждой детали. У «Бахи» отдельно проверьте положение запаски в кузове. Сейчас модель выбирается по классу, поэтому персональный кузов нужно привязать к ID машины. В проекте за это отвечают `CarBody.cs` и `CarBodies.cs`.

У вагона сохраните отдельный игровой кубок и привязку зоны захвата. Совместите геометрию настила и правой рампы с их коллайдерами. В локальных координатах Unity нос направлен по +Z, правый борт по +X. Положение деталей задают `TrainRouteArt.cs` и `TrainRoute.cs`.
