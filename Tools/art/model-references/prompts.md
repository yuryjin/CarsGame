# Референсы CarsGame для Tripo и Meshy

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
One squat 6x6 armored arcade racing truck, 4.8 m long and 2.2 m wide. Exactly three evenly spaced axles, six equal tires, three individual wheel arches visible on each side. Low wedge nose, split windshield, stepped armored cab, thick rounded front bumper hoop, twin rear doors. Empty circular roof mount and one short aerial at the vehicle's right rear. Terracotta paint, dark graphite chassis, cream lamps. Low-poly flat faces, broad clean color blocks. No weapon, tracks, decals, people or scenery.
```

**Meshy**

```text
Single low-poly armored racing truck. Give each side three separate angular wheel cutouts, one tire in each, with equal axle spacing. Long 4.8 by 2.2 m terracotta hull with a low sloping nose, divided dark windshield and two flat rear doors. Graphite bumper hoop and alloy wheels. Cream headlamps, red tail lamps. Roof has an empty flat round mount and one right-rear aerial. Keep wheels distinct from the chassis. Matte vertex-color style. No gun, tracks, lettering or ground.
```

## Дюна · открытый багги

**Tripo**

```text
One compact open two-seat sandrail buggy, 3.7 m long, 1.9 m wide. Four exposed off-road tires, two per side. One additional spare stands upright on the rear centerline, hub facing backward. Tall tubular roll hoop with a broad X brace behind the seats. Open cockpit, two dark seats, daylight visible through the cage. Short ochre-yellow wedge nose, two round headlamps, muted teal side panels, graphite tubing. Faceted low-poly arcade game asset. No closed cabin, roof lamps, cargo bed, driver or ground.
```

**Meshy**

```text
Build a light sand-rail buggy with a narrow ochre nose and muted teal flanks on a black tube frame. Four large road wheels on two axles. Give the open two-seat cockpit a tall roll cage and a visible X behind the seats. Center one upright spare tire at the tail with its hub visible from behind and its thin edge visible in profile. Two round cream lamps. Compact 3.7 by 1.9 m footprint. Simple chamfered planes, flat paint, open gaps in the cage. No windshield, pickup bed, passengers, weapons or scenery.
```

## Баха · гоночный пикап

**Tripo**

```text
One desert trophy pickup, 4.3 m long, 2.05 m wide. Short enclosed single-row cab, long open rear bed with low sides and a flat tailgate. Strap one spare wheel flat inside the bed, hub facing up. A roll hoop stands immediately behind the cab. Four small amber roof lamps. Four large off-road tires on two axles, flared fenders, high clearance. Oxblood-red paint, one cream diagonal band per side, warm gray trim. Clean low-poly arcade vehicle. No camper shell, rear seats, exterior spare, logos or ground.
```

**Meshy**

```text
Stylized single-cab desert racing pickup, 4.3 by 2.05 m. Keep the cab short and the open bed long. Model a recessed bed floor, broad rear fenders and a solid tailgate with red lamps. A single spare tire lies horizontally in the bed under two straps. One bed hoop behind the cab, four amber roof lights, four chunky running tires. Dark red body, cream diagonal flank stripe, matte gray trim. Large readable facets. No crew cab, bed cover, vertical spare, lettering, people or base.
```

## Последний перегон · хвостовой вагон с кубком

**Tripo**

```text
One unpowered railway flatcar with a long open timber deck, 15.8 by 4.6 m before the ramp. Rust-red steel frame, three axles, six solid rail wheels. Gold two-handled cup on a short dark plinth near the forward end. A single deployed boarding ramp drops sideways from the RIGHT edge just behind mid-length, two yellow edge strips. From the front it projects left in the image. From the rear it projects right. Faceted low-poly arcade prop, matte colors. No second ramp, rails, locomotive, cargo or scenery.
```

**Meshy**

```text
Single asymmetrical rail flatcar. Low rusty steel frame with an open 15.8 m long, 4.6 m wide timber deck on six rail wheels, three per side. Center a gold trophy cup near the forward end. Behind the midpoint attach ONE broad steel ramp to the vehicle's right edge only. The ramp slopes out sideways to ground level and has yellow edges. The left edge stays clear. Add two red markers at the tail. Keep trophy and ramp distinct. Matte, low-poly game geometry. No engine, track, additional cars or base.
```

## Подготовка к Unity

На референсах машины показаны в сборе. В игре колёса, турель и элементы обвеса устанавливаются отдельно. При импорте кузова совместите арки со штатными осями и оставьте по одному экземпляру каждой детали. У «Бахи» отдельно проверьте положение запаски в кузове. Сейчас модель выбирается по классу, поэтому персональный кузов нужно привязать к ID машины. В проекте за это отвечают `CarBody.cs` и `CarBodies.cs`.

У вагона сохраните отдельный игровой кубок и привязку зоны захвата. Совместите геометрию настила и правой рампы с их коллайдерами. В локальных координатах Unity нос направлен по +Z, правый борт по +X. Положение деталей задают `TrainRouteArt.cs` и `TrainRoute.cs`.
