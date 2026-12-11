# The craft and farming pages (D625)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D625: The Library opens a craft page that costs a recipe at the marketplace's prices, each ingredient bought in exact lots or crafted the cheaper way, and a farming page that ranks the monsters by what their drops are worth over N fights of one of them

*2026-11-30, outside the roadmap's steps, the owner's ask; the farming model and the lot rule are the owner's. Builds D619,
D620, D622, D624; leans on D146, D333, D513, D547.*

- **Where they are.** Two tabs of the editor (`CraftViewModel`, `FarmingViewModel`, `CraftView`, `FarmingView`), opened by two
  buttons of the Library's header (a hammer, crossed swords), the View menu and the command palette, remembered with the other
  tabs. They read the host through `ProfitSources`: the recipes, the drops and the sub-areas' monsters of D624, the prices
  (`PriceBook` over `IItemLotPrices`, else the cheapest lot `IItemPrices` knows, flagged as an estimate), the trips that fetch
  them (`IItemPriceTrips`), the characters and their loot (`ILootHistory`). A pack without the new entries says to update
  the game data. The pure reckoning is in `D3B.Bot.Crafting` and `D3B.Bot.Farming`, tested apart.
- **Exact lots, the owner's rule.** An ingredient is bought in exactly its quantity, never more, split by the lots on sale from
  the largest to the smallest (`ExactLots.Split`): 71 is 7 lots of 10 and 1 of 1, not a lot of 100 nor 71 of 1; 1,234 is
  1 × 1,000, 2 × 100, 3 × 10, 4 × 1. A size nobody sells passes its share to the next smaller one; a remainder no lot of 1
  covers leaves the ingredient not fully priced. The row's tooltip writes the split, « 7 × 10 + 1 × 1 = 1 810 K ».
- **Buy or craft, down the tree.** An ingredient with a recipe is crafted when its own ingredients, each had its cheaper way,
  cost less than its exact lots; bought otherwise, or always when the player pins it; missing when neither is priced
  (`CraftPlanner`). The item asked for is crafted. A recipe is one item a craft; a loop or a tree deeper than 12 is cut. The
  total is the sum of the ways chosen, « ≥ » while a price is missing, which the page lists with the prices older than 24 hours
  (`PriceBook.StaleAfter`) and « Fetch prices », which sends the character chosen through the marketplaces that sell them.
- **Profit, return and shopping.** The item's price is its cheapest price of one on the marketplace, times the quantity; the
  profit is that minus the total, the return the profit over the total. The shopping list counts every bought node of an item
  once, against the stacks the character online carries, and splits what is left to buy into exact lots.
- **The smithmagic workspace** says the item's craft cost in its header, small, when the item has a recipe, and the craft plus
  the kamas of the runes the run spent.
- **The farming model, the owner's.** No group is drawn: every fight holds exactly one of the monster. A drop's chance is
  min(100 %, percent × prospecting / 100 × (1 + bonus / 100)), 0 under the drop's prospecting threshold (`DropRates`); the
  percent is the average of its grades unless a grade is chosen. Over N fights (1,000 unless said) it drops N × chance, at most
  N × its most a fight; its worth is that count times the price of one. The monsters are ranked by their drops' worth, then
  their id (`FarmingForecasts`); a drop without a price counts as nothing and is said. Drops with the client's criteria are
  flagged and not judged. The formula is the tooltip of the « ? » and of the worth's column.
- **The page's filters and views.** The character gives its prospecting (characteristic 48) and level, which the player may
  change; the levels, an area and a sub-area (D624's sub-areas' monsters), a search of a monster or a resource, and « only my
  fighting profile's sub-areas » when its profile names them (`ProfileZones`: the place chosen's sub-areas or area, a zone's
  sub-areas and maps; the automatic place and other behaviors are not known ahead). Columns sort on a press, again to turn
  the order; the first 150 rows show. A row unfolds into its drops. « Resources » gives each resource the monster that drops it
  most. An hour's worth divides by N times the character's average fight, from its recorded fights' durations.
- **My fights.** For each monster the character fought, its drops' count a fight against the forecast at each fight's own
  prospecting and number of the monster (`LootCalibration`). A fight's loot is the group's: an item several of its monsters drop
  is counted for each, which the page says.
- **Rejected.** The cheapest combination of lots that may buy more than needed (a lot of 100 for 71 when cheaper): the owner
  never overbuys. Drawing random groups by the sub-areas' monsters: the owner chose one monster a fight, which reads plainly. An
  hour's worth from the time between two fights, walking and banking included: the loot's records hold the fights' own
  durations, and the time between them mixes the bot's other work. A data grid control: the studio draws its tables with its
  own rows and headings (D547), which the pages reuse (`Button.ColumnHead`, `Border.TableRow`, `TextBlock.Cell`).
