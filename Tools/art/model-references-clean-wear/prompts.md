# CarsGame · чистая окраска с умеренными потёртостями

На этих референсах вымытые машины сохранили царапины от касаний. На вагоне сталь слегка отполирована в местах въезда.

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
One low-poly 6x6 racing truck, 4.8 by 2.2 m. Terracotta armored wedge, split windshield, twin rear doors, graphite bumper hoop, cream lamps. Three equal tires and three arches per side. Empty round roof mount, aerial at right rear. Freshly washed satin paint. A short tapered silver-gray rub on the LEFT front wheel arch has a fine scratch beside it. One corner of the bumper hoop is lightly burnished. Keep the opposite arch intact and almost all paint smooth. Dry black tread, clear glass. No mud, dust, grease, rust, decals or weapons.
```

**Meshy**

```text
Create a squat terracotta armored truck with three axles, six wheels and individual wheel cutouts. Size 4.8 by 2.2 m. Low stepped nose, divided windshield, dark tubular bumper, double rear doors, empty circular roof fitting, short right-rear aerial. Paint one thumb-width gray contact scuff across a short stretch of the LEFT front flare and lightly rub one bumper corner. The mark follows the flare across front and left views. Clean satin panels, graphite tires, bright lamps. No dirt, dust, mud, oil, rust, dents or deep gouges.
```

## Дюна · открытый багги

**Tripo**

```text
Open two-seat sand-rail buggy, 3.7 by 1.9 m. Four black running tires, a single upright spare centered at the rear with hub facing back. Graphite tube frame with X brace behind the seats, ochre nose, two round lamps, muted teal half-doors. One hand-length diagonal hairline scrape shows gray primer low on the LEFT teal half-door. Slightly smooth the lower tube at the entry point. Keep the right panel clean and evenly painted. Washed wheels, fresh yellow paint. No mud, dust, grease, rust, glazing or driver.
```

**Meshy**

```text
Make a compact, clean low-poly buggy with a two-seat open cockpit, dark X-braced cage, four exposed wheels and one vertical rear spare. Footprint 3.7 by 1.9 m. Keep the ochre nose and round headlamps bright. Put one shallow diagonal silver-gray mark about a hand long on the LEFT teal half-door. Add a small satin patch where the lower entry tube gets rubbed by a boot. Leave broad panels, tire lugs and frame joints clean. No dirt, mud, dust, grease, rust, paint flakes or windshield.
```

## Баха · гоночный пикап

**Tripo**

```text
One clean low-poly trophy pickup, 4.3 by 2.05 m. Short enclosed cab, long open bed, oxblood red paint with a cream diagonal side band, gray flares. Four off-road tires, four amber roof lights, a bed hoop and one spare strapped flat in the bed. One shallow handspan-long gray scratch on the RIGHT rear bed corner curls just onto the right tailgate edge. Give the entry step a short satin-polished edge. Keep almost all red and cream paint intact. No dirt, mud, dust, grease, rust, dents or logos.
```

**Meshy**

```text
Build a single-cab racing pickup with four clean black tires, four amber roof lamps, an open bed, hoop and horizontal spare. Size 4.3 by 2.05 m. Oxblood body, uninterrupted cream stripe, warm gray trim. A short thin scrape follows the RIGHT rear bed corner and ends just inside the right edge of the tailgate. It appears on the right profile and rear view. Lightly burnish the step's outer edge. Dry clean paint, clear windows and lamps. No dust, mud, grease, rust, bed cover or scenery.
```

## Последний перегон · хвостовой вагон с кубком

**Tripo**

```text
One unpowered low-poly rail flatcar. Clean timber deck 15.8 by 4.6 m, red-oxide painted steel frame, six solid wheels on three axles. Bright gold two-handled cup on a dark plinth near the front. Behind mid-length a single yellow-edged ramp slopes out from the RIGHT side. Give its outer lip one short silver scuff. Two narrow satin-polished contact zones on raised ridges catch the light; preserve the steel color. Smooth paint elsewhere. No dirt, dark tire tracks, dust, mud, grease, rust, rails or cargo.
```

**Meshy**

```text
Long timber-deck rail flatcar, 15.8 by 4.6 m on three axles. Red enamel frame, bright gold cup near the front, two red tail markers. One boarding ramp on the RIGHT flank behind center projects to the viewer's left from the front and right from the rear. On the ramp, add one short silver rub at the outer lip and two thin, lightly polished contact zones on the raised ridges. Keep deck wood, yellow ramp edges and hubs clean. Low-poly satin finish. No black tire marks, dirt, dust, mud, grease, rust or other cars.
```

## Подготовка к Unity

На референсах машины показаны в сборе. В игре колёса, турель и элементы обвеса устанавливаются отдельно. При импорте кузова совместите арки со штатными осями и оставьте по одному экземпляру каждой детали. У «Бахи» отдельно проверьте положение запаски в кузове. Сейчас модель выбирается по классу, поэтому персональный кузов нужно привязать к ID машины. В проекте за это отвечают `CarBody.cs` и `CarBodies.cs`.

У вагона сохраните отдельный игровой кубок и привязку зоны захвата. Совместите геометрию настила и правой рампы с их коллайдерами. В локальных координатах Unity нос направлен по +Z, правый борт по +X. Положение деталей задают `TrainRouteArt.cs` и `TrainRoute.cs`.
