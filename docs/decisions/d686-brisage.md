# The brisage (D686)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The marketplaces'
prices are [D619](d619-marketplace-prices.md); the price fetch modes [D628](d628-price-fetch-modes.md); the exo profit
[D632](d632-exo-profit.md).

## D686: The craft page's « Brisage » tab says for each item what breaking it into runes brings at its coefficient, with and without focus, against what getting it costs; the coefficients come from a HAR export of DoFocus or, with the player's own session, from DoFocus itself

*2026-12-12, outside the roadmap's steps, asked by the owner: port the brisage of his earlier tool (`automation-tool`) and
improve it. DoFocus gave the owner its permission to read the coefficients with his session.*

- **The maths** (`D3B.Engine.Brisage`), the earlier tool's to the digit, pinned on its own values:
  - A line's factor (`Brisage.RuneFactor`): 3 × roll × rune weight × item level ÷ (200 × rune bonus) + 1, and for a malus
    3 × roll ÷ (200 × rune bonus) + 1. Its runes without focus: factor × coefficient ÷ 100 ÷ the rune's weight, none for a
    malus. The roll is the middle of the line's bounds rounded half up (`DefaultJet`, `JetRange`), its maximum or minimum,
    or the one the player typed.
  - Focus on a line: half the sum of every line's factor + half its own, × coefficient ÷ 100 ÷ weight; no focus on an exo
    line, on a malus nor on the hunting weapon line (696969).
  - Rounding (`RuneRounding`): default (runes kept with their fraction, the exo lines' kamas summed raw then rounded),
    floor or ceil; kamas rounded half up.
  - The best strategy is the greatest of « without focus » and each line focused.
  - Getting the item costs the least of its craft and its cheapest price (`BrisageDeal`); profit = runes − cost, ROI =
    profit ÷ cost, the break-even coefficient = coefficient × cost ÷ runes, listed up to 4,000 % unless the filter says less.
- **The coefficients** (`D3B.Bot.Brisage`), one table, `Coefficients` in the database (`CoefficientRecorder`): by server
  and item, the value, DoFocus's date and revision, when it was imported and its source, `har` or `live`. Each new date is
  kept beside the older ones, the latest read; a date already kept is the same value again and is skipped.
  - **HAR** (`HarCoefficientSource`): a browser's export of DoFocus, picked as a file; there is no paste box. Each entry's
    URL, status and body are read, and of the requests to `https://dofocus.fr/api/` the latest one's
    `__Host-dofocus-access` cookie, the player's session (`AccessToken`). No other cookie nor header is read, kept,
    logged, copied or sent. The page says so and asks to delete the file after use.
  - **Live** (`DofocusCoefficientSource`), with the session the last HAR imported held (« Jeton DoFocus »):
    - `GET https://dofocus.fr/api/coefficients/by-server/<server>?ids=…`, 50 items a request, one at a time, 1.5 s between two;
    - only the item shown or the items the filters list, never all the items unasked; « Stop » ends it;
    - the headers a browser sends from the site: `Accept`, `Origin`, `Referer`, a Firefox `User-Agent` ending in « D3B »,
      and the cookie; no cookie jar, no redirect followed;
    - 429 and 5xx tried again 4 times at most, waiting `Retry-After` or 2 s doubled each time, at most 60 s;
    - a 403 with DoFocus's policy stops at once, its text shown, never retried; a 401, a redirect, `ACCESS_REQUIRED` or
      a page instead of JSON stops with « Jeton DoFocus expiré : réimportez un HAR ».
  - **The session** (`DofocusTokenStore`) is kept in `dofocus-token.bin` beside `app.json`, never in it: on Windows
    encrypted by DPAPI for the current user; elsewhere in plain, readable by the user alone, which the page says. It is
    never written to a journal, a drawing or a report: every message passes `DofocusToken.Redact`, and the page never
    shows it, only « Jeton DoFocus : repris du HAR le <date> », « aucun » or « expiré », with « Tester » and « Oublier le jeton ».
- **The page** (`BrisageViewModel`, `BrisageView`): the coefficients' source and the filters on the left (server, type,
  level, name, least profit and ROI, highest break-even, profitable only, the roll read and the rounding), a table sorted
  by any column, the item's detail on the right (each line's roll, which the player may type, its rune and price, which
  the player may set, its runes without and with focus, the steps of the reckoning), the best by profit and ROI; copy and
  export as CSV. An item without a coefficient, a rune's price or a cost is listed last and says what it lacks. Two lines
  on the page say how to save the HAR on dofocus.fr and what to click next; every button says what it did or why it did
  nothing in the status line under the import, and an import says how many of its coefficients the current list shows.
- **Rejected:**
  - Reading every item's coefficient unasked: DoFocus allows its reading at the player's request, not a scan.
  - The session in `app.json`: a bug report carries the preferences' host, a file of its own keeps it apart.
  - The coefficient read in game: not done; `ICoefficientSource` takes such a source later.
  - The session pasted in a box of its own, and the HAR pasted: the owner could not paste a HAR of several megabytes, and
    two places for one cookie confused him; the file holds both.
