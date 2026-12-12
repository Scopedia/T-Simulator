# T-Simulator — GDD (Game Design Document)

Boran · December 2, 2026

## 1. High Concept

T-Simulator is an ETS2-style 3D train career game: you carry cargo and passengers to earn money, and grow your railway company by moving from coal-fired steam locomotives to diesel and then electric.

## 2. Core Loop

Pick a job → build the train → drive → deliver → earn money → upgrade.

```
Pick a job ──► Build the train ──► Drive ──► Deliver ──► Upgrade
    ▲                                                      │
    └──────────── money earned unlocks better-paying jobs ─┘
```

## 3. MVP

**Controls:** W forward · S brake / reverse · A/D choose the next switch (left/right) · Mouse camera · E couple/uncouple wagons · M map · Tab job board · R rewind · T speed up time · Esc menu

**Core mechanics:**

- Driving on rails; every line has a speed limit, and exceeding it on a curve derails the train.
- Adding and dropping wagons, and turning the train around on a turntable.
- Cargo and passenger jobs; on-time delivery earns money.
- Buying new locomotives and wagons, and repairing old lines.
- GPS shows the fastest route.
- Day-night cycle: the headlight turns on at night.
- 
## 4. Win / Lose

- **Win:** Reach a company value of ₺2,000,000 and own an electric locomotive.
- **Lose:** Go bankrupt (money runs out and the debt cannot be paid).
- **Penalties:** Late deliveries reduce the payment; derailing costs money for repairs.
- 
## 5. Visual and Audio Style

- **Visual:** Low-poly 3D models, mountains, rivers, viaducts and the sea; an ETS2-like HUD (mini map, speed and fuel in the bottom right).
- **Audio:** Locomotive engine sounds, the rhythmic clack of the rails, horn, station announcements; calm music in the menus.

## 6. Out of Box (Out of Scope)

Multiplayer, in-cab camera, other trains on the map, walking passengers, weather, story mode, mobile version.
