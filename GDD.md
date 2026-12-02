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

**Controls:** W/S throttle-brake · Mouse camera · E couple/uncouple wagons · M map · Tab job board · R rewind · Esc menu

**Core mechanics:**

- Driving on rails; every line has a speed limit, and exceeding it on a curve derails the train.
- Adding and dropping wagons, and turning the train around on a turntable.
- Cargo and passenger jobs; on-time delivery earns money.
- Buying new locomotives and wagons, and repairing old lines.
- GPS shows the fastest route.

## 4. Win / Lose

- **Win:** Reach a company value of
