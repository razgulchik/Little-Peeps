# Little Peeps settlement model

[Open the 40% age-by-age results](fill-40/settlements-by-age.html) to see opening stock, purchases, closing stock and spending for all 21 purchasable structures. The model gives equal weight to three player styles on each of 240 islands. Each town targets the nearest whole cell to 40% of its free dry land at the end of each age. The [matched 20% results](settlements-by-age.html) use the same islands, styles and price settings.

Follow the same expansion-first town on seed 24, including every purchase, price and age fee, in the [40% build](fill-40/example-build-ages-1-10.html) and the [20% build](example-build-ages-1-10.html).

These are forecasts conditional on a player reaching the age and filling that target. The game's analytics records run duration. Estimating the actual population average would require age-by-age purchase observations. The sample spread measures how islands and the assumed behaviors differ.

## What the player decides

1. **Look at the island and the wallet.** The town begins with the configured resources, one starter House and the Pier. Nature supplies the actual food patches, trees, rock, and animal dens on that map. Paid buildings, reserves and price growth carry over between ages. The model pays each construction bill and each age fee in its own currency. Waiting accrues estimated income from the existing town.
2. **Identify the next bottleneck.** The player considers the next two age fees, recent construction spending, and the resource mix in offerings. If an age fee needs a currency the town cannot earn, a viable source takes priority. A natural rock or fox den can change whether a Quarry or Market is worth its land. Age XX uses construction and offering demand after the final age fee has been paid.
3. **Compare the next legal purchases.** Each candidate gets a fresh production estimate with the existing crew. The decision weighs incremental output across currencies, wait to afford it, price relative to how quickly its currency is earned, footprint and individual tastes. A player saving Stone for a workshop can spend Food on Bamboo along the way. A new workshop can be tried when its site, crew and financing allow it.
4. **Extend productive fields.** Depending on the style, a player will prioritize an affordable field or farm tool whose extra output in its own resource covers the quote within their planning horizon at 1:1. Wheat and Bamboo can be harvested on the way to another destination. All fields compete for a finite number of crossings, and a patch also has to regrow. Each specialist can work only while a resident and a tool are available. Once the desired shifts are covered, the crop inventory grows when another field earns its place.
5. **Fill the land target.** Placement respects terrain, natural and starter footprints, irregular building masks, occupied cells, fences, river frontage, and the Bloomery's adjacency requirement. Flexible buildings tend to leave meadow and waterfront for structures that use them. When an essential producer has no site, the player can sell a replaceable crop, rack or fence to clear one. A Bridge spans an actual river cell between banks. A Fence segment runs along a field, livestock pen or Sawmill. Both require Wood and earn their place through an assumed routing benefit. Both contribute zero dry cells.

The amount of free land is measured before paid construction. An island with 101 free dry cells has a 40-cell budget at 40% fill, or 20 cells at 20% fill. The free starter House is included when pricing the first paid House and determining population. The cohort tables count paid Houses. The individual build also includes the starter House in the town inventory.

## Which assumptions drive the average?

| Player style | Contacts per resident per minute before route adjustments | Payback horizon | Chance to favor a qualifying farm purchase per decision | Chance to try a viable new workshop per age | Income reserved for offerings and other spending |
|---|---:|---:|---:|---:|---:|
| Crop grower | 18 | 5 min | 75% | 18% | 15% |
| Expansion first | 22 | 3.5 min | 32% | 32% | 25% |
| Workshop builder | 20 | 8 min | 18% | 70% | 20% |

Each simulated player also varies contact frequency by up to 15%, has persistent preferences across the purchase cards, and can favor either crop. Purposeful field crossings have a separate opportunity budget of up to 75% of regular contacts along those same outings. Capped staffing shares keep farmers, lumberjacks, hunters, miners, blacksmiths and ordinary workers within the same resident pool. Useful crossings, waits for resources, routing gains and individual player tastes are model assumptions.

The default perk scenario starts on a fresh profile. It samples one common three-card choice every second age beginning at II or III, using the live catalogue, weights, age gates, prerequisites and level limits. Players can favor relevant offered cards. The model applies crop regrowth, workforce, yield, building-count bonuses and a subset of other production effects. It approximates animal visits, forge cycles, Market visits, Mill sack pickups and sluice washes. Fine-grained physics, competition for individual fuel trees, and exact perk interactions remain sources of uncertainty. In the game the offering clock determines perk timing. The model uses an income reserve and a draft cadence to estimate the mix at every age. Timed offering survival and the distribution of prestige profiles would require separate measurements.

## What changes when the target rises from 20% to 40%?

Figures are means at the end of the age. Construction includes Fences and Bridges and deducts sale refunds. Construction and age fees are cumulative, with all five currencies valued at 1:1 for the comparison.

| Age | Wheat at 20% | Wheat at 40% | Bamboo at 20% | Bamboo at 40% | Building spend at 20% | Building spend at 40% | Age fees |
|---|---:|---:|---:|---:|---:|---:|---:|
| I | 2.9 | 4.0 | 2.0 | 2.4 | 14 | 33 | 0 |
| IV | 4.0 | 7.3 | 5.2 | 8.6 | 148 | 511 | 177 |
| X | 8.5 | 17.2 | 10.1 | 19.5 | 888 | 4,200 | 1,513 |
| XV | 12.7 | 26.2 | 14.4 | 28.6 | 2,185 | 12,004 | 4,123 |
| XX | 17.9 | 34.9 | 18.7 | 36.9 | 4,450 | 26,277 | 9,018 |

At 40% the average town enters Age IV with 6.2 Wheat and 8.3 Bamboo. It closes the age with 7.3 and 8.6. All 720 towns buy both a Mill and a Sawmill by XX. At 20% the median buyer had 6 Wheat before their first Mill and reached that purchase in Age VIII. At 40% those medians are 8 Wheat and Age V. For the first Sawmill, the medians move from 11 Bamboo and Age XII to 10 Bamboo and Age V.

By XX paid buildings occupy 276.7 of 691.8 free dry cells on average, up from 138.4 at 20%. Construction costs 5.91 times as much, reaching 2.91 times the cumulative age fees. Houses account for 12,683 Food, or 48.3% of the 40% construction budget. At 20%, the town averages 10.7 paid Houses and spends 2,260 Food on them. At 40%, it averages 20.1 paid Houses.

## Contact-rate and perk sensitivity at 20% fill

| Condition across the same islands | Age IV closing Wheat | Age IV closing Bamboo | Age XX closing Wheat | Age XX closing Bamboo |
|---|---:|---:|---:|---:|
| 20% fill | 4.0 | 5.2 | 17.9 | 18.7 |
| 35% fewer worker contacts | 3.6 | 4.9 | 15.5 | 17.6 |
| 50% more worker contacts | 4.3 | 5.4 | 20.6 | 21.1 |
| Optional drafts disabled | 3.9 | 5.1 | 17.7 | 18.8 |

At 20% fill, the middle 80% of buyers held 3–13 Wheat before their first Mill and 5–17 Bamboo before their first Sawmill. All 720 towns bought a Mill and 715 bought a Sawmill by XX. For crop growers alone, the corresponding medians were 11 Wheat and 14 Bamboo. For workshop builders they were 4 Wheat and 6 Bamboo.

## Reproduce or change the assumptions

Use Node.js 22 or later from the project root. The model has no package dependencies.

```sh
node Prototypes/SettlementModel/run.mjs
node Prototypes/SettlementModel/run.mjs --fill 20 --out .utmp/settlements-20
node Prototypes/SettlementModel/run.mjs --mix 60,25,15 --out .utmp/settlements-more-growers
node Prototypes/SettlementModel/run.mjs --traffic 1.5 --out .utmp/settlements-high-traffic
node Prototypes/SettlementModel/run.mjs --no-drafts --out .utmp/settlements-without-drafts
```

`--fill` sets the target percentage of free dry cells and defaults to 40. Results for 40% go into `fill-40/`. Use `--out` to choose another directory. A run that includes seed 24 also writes the ten-age purchase ledger for its expansion-first player.

`--mix` weights crop growers, expansion-first players and workshop builders in that order. It reweights each simulated town for means, ownership and percentiles. First-workshop statistics use buyers only. The denominator displayed in the report is the number of contributing simulated histories. `--seeds` runs the first 1–240 maps. An optional `--trace path.json` writes each purchase or sale with its age and location.

- [Building counts and spending at 40%](fill-40/building-counts.csv) contains 20 ages × 21 cards for the pooled forecast and each style. It includes opening and closing counts, gross purchases, sales, central percentiles, probability of ownership, occupied cells, currency and net spending per building.
- [Land and spending at 40%](fill-40/age-totals.csv) gives free and occupied cells, the number of towns meeting the rounded quota, spending in each construction currency and cumulative age fees.
- [Production assumptions](production.mjs) defines worker time, crop crossings, gathering, workshop use, perk sampling and the three styles. [Purchase decisions](simulate.mjs) defines the wallet, age priorities and build order.
- [Game data](game-data.mjs) reads current Unity assets for prices, footprints, unlocks, rewards, perks, source yields, starting stock and age fees. The bundled terrain sample freezes the current game's native island-generator output for seeds 1–240, using Meadow Start and uniform choices from the legal expansion offers. This keeps comparisons on the same maps when prices or behavior change. A change to terrain generation requires a new map sample.

Independent replays through the game's C# placement rules checked **131,735 purchases and 49 sales at 40%**, and **71,736 purchases and 6 sales at 20%**. All 14,400 age-end snapshots in each scenario met the rounded quota. The first 80 prices of all 21 cards also matched the game's C# price function. Each model run checks that wallets can fund purchases, paid footprints sum to occupied dry cells, spending by building reconciles with wallet charges and closing stock reconciles with purchases and sales.
