# What you own

Nightshift writes this file in the same merge as each change to the feature: from the spec and the plan the owner approved, and a line under Changes for each light change. "What it does" and "Interface" are the feature as it is now; each request that built or changed it keeps its own section below them, the newest last.

## What it does

The owner keeps a list of their places (sorting boxes, trays, bulk storage). Each part has a count per place. Sorting adds to a part's count in a chosen place, and a correction sets a count to an exact number. The parts list shows each part's total, and a part's own view shows how many are in each place.

When the part picked or the place chosen on the Sort page turns out to be gone on Add, nothing is saved, only the gone part and/or place is reported (no other refusal messages), places and parts are reloaded without it, and the typed count is cleared when the part is gone; the find text is kept. When the last place was the gone one, the page shows its no-places state with the gone message.

## Interface

The feature as it is now, after every request below: its pages and addresses, what each page shows in each state, the test IDs of its controls, its field limits and its API routes.

### Pages

- **Parts** at `/`
  - `nav-parts`: Link in the menu at the top of every page, to the parts list (/). Present on every page.
  - `nav-places`: Link in the menu at the top of every page, to the Places page (/places). Present on every page.
  - `nav-sort`: Link in the menu at the top of every page, to the Sort page (/sort). Present on every page; following it changes pages inside the app without reloading.
  - `part-form`: The form to add a part.
  - `part-article-number`: Text input in part-form for the new part's article number.
  - `part-name`: Text input in part-form for the new part's name.
  - `part-save`: Button that sends part-form; on success the form is emptied and the list reloads.
  - `parts-list`: The table of parts, in natural order of article number.
  - `part-row`: One row per part in parts-list.
    - Told apart by: the article number, in part-row-number
  - `part-row-number`: Cell inside part-row holding the part's article number as saved, as the text of the link part-row-open.
  - `part-row-open`: Link (a) inside part-row-number, its text the article number; goes to the part's own page /parts/{id} without reloading the page.
  - `part-row-total`: Cell inside part-row with the part's total over all places, only the number, written with a comma between thousands (e.g. 230, 1,230); 0 for a part held in no place.
  - `part-row-name`: The part's name inside part-row.
  - `part-row-delete`: Button in part-row opening part-delete-confirm.
  - `part-delete-confirm-yes`: Button that deletes the part; the part's counts in every place are deleted with it.
- **Places** at `/places`
  - When empty: place-form and an empty places-list (no place-row), with places-empty saying 'No places yet.'
  - When filled: place-form and places-list with one place-row per place, in place order (see GET /api/places); no places-empty.
  - While loading: place-form and an empty places-list; neither places-empty nor the load-failed message.
  - When loading fails: place-form, an empty places-list and a message (role alert, no test ID) saying the places could not be loaded; no places-empty.
  - `place-form`: Form to add a place.
  - `place-name`: Text input (type text) in place-form for the new place's name. Emptied after a successful add; keeps what was typed after a refusal.
  - `place-save`: Submit button of place-form; sends POST /api/places with the name as typed. On 201 the field empties and the list reloads. Also removes place-remove-refused and place-gone.
  - `place-form-error`: One message in place-form per reason adding was refused, in the server's order (placeNameTaken first); text is the server's message; attribute data-code is the error code. All removed when the form is sent again.
  - `places-list`: List of places in place order: alphabetical ignoring letter case, accented letters filed with their plain letter (exact rule under GET /api/places), as the server returns them.
  - `places-empty`: Shown only when there are no places, also after the last one is removed; text 'No places yet.'
  - `place-row`: One item per place in places-list.
    - Told apart by: the place name, in place-row-name
  - `place-row-name`: The place's name as saved, inside place-row.
  - `place-row-rename`: Button inside place-row. Click: removes place-remove-refused and place-gone, closes any open place-edit-form (unsent) or place-remove-confirm, then opens place-edit-form for that place.
  - `place-row-remove`: Button inside place-row. Click: removes place-remove-refused and place-gone, closes any open place-edit-form or place-remove-confirm, reloads the places, then shows place-remove-refused (pieces > 0, no question), place-gone, or opens place-remove-confirm.
  - `place-edit-form`: Form to rename one place, inside its place-row. Present only while a rename is open; at most one place-edit-form or place-remove-confirm on the page, never both. Closes after a successful save, a cancel or a placeGone answer.
  - `place-edit-name`: Text input (type text) in place-edit-form, opened with the place's name as listed; keeps what was typed after a refusal.
  - `place-edit-save`: Submit button of place-edit-form; sends PUT /api/places/{id}. On 200 the form closes and the list reloads; on 404 the form closes, place-gone shows and the list reloads.
  - `place-edit-cancel`: Button in place-edit-form that closes it without sending anything.
  - `place-edit-error`: One message in place-edit-form per reason the rename was refused, in the server's order (placeNameTaken first); text is the server's message; attribute data-code is the code. All removed when the form is sent again.
  - `place-remove-confirm`: In-page confirmation (not a browser dialog) for removing one empty place. Present only while asking. Closes on cancel, or on any answer to place-remove-yes except an unexpected failure.
  - `place-remove-question`: Text in place-remove-confirm asking whether to remove the place, containing the place's name exactly as listed.
  - `place-remove-yes`: Button in place-remove-confirm that sends DELETE /api/places/{id}. On 204 or 404 the confirmation closes and the list reloads (404 also shows place-gone); on 409 it closes and place-remove-refused shows the server's message.
  - `place-remove-cancel`: Button in place-remove-confirm that closes it; nothing is sent and the place is unchanged.
  - `place-remove-refused`: Page message (role alert) shown when removing a place that holds parts is refused: '"{name}" still holds {pieces} pieces, so it can't be removed.', pieces being the total over all parts written like 1,230. No place-remove-confirm is shown with it.
  - `place-gone`: Page message (role alert) saying the place no longer exists, after a rename or remove found it gone.
- **Sort** at `/sort`
  - When empty: sort-no-places, saying to add a place first, with a link to /places; no sort-form. After a gone answer to sort-add removed the last place, also one sort-error per gone item (placeGone, then partGone) until the page is left.
  - When filled: sort-form with sort-place, sort-find, sort-count and sort-add; no sort-no-places. Each time the page is opened (in-app or by a reload) sort-find and sort-count are empty and there is no sort-picked, sort-error or sort-added; on a reload sort-place is also back to ''. This page does not keep picks or typed text through a reload or page change (A4 is not applied to it yet); checks must not expect them kept.
  - While loading: Neither sort-form nor sort-no-places.
  - When loading fails: A message (role alert, no test ID) saying the places or parts could not be loaded; neither sort-form nor sort-no-places.
  - `sort-no-places`: Message shown when there are no places, telling the owner to add a place first, with a link to /places.
  - `sort-form`: The adding steps; present only when at least one place exists.
  - `sort-place`: Select (single choice) for the place to add to. First option has value '' and means no place picked; then one option per place, its visible label the place name, in place order. Keeps its choice across adds and in-app page changes (menu links); back to '' after a reload, when that place is no longer listed, or after a placeGone answer to sort-add. Keeps its choice after a partGone-only answer.
  - `sort-find`: Text input (type text) for text that finds a part. Typing in it drops the picked part. Cleared after a successful add; kept after a refusal and after a placeGone or partGone answer; empty whenever the page is opened, also after an in-app page change or a reload.
  - `sort-matches`: List of parts matching the find text (article number or name contains it, ignoring letter case and end spaces), in natural order of article number, from the parts as last loaded (reloaded after a gone answer). Present only when the trimmed text is not empty, no part is picked and at least one part matches.
  - `sort-match`: Button inside sort-matches, one per matching part; click picks that part.
    - Told apart by: the article number, in sort-match-number
  - `sort-match-number`: The part's article number as saved, inside sort-match.
  - `sort-match-name`: The part's name as saved, inside sort-match.
  - `sort-no-match`: Text 'No part matches.'; present only when the trimmed find text is not empty, no part is picked and nothing matches.
  - `sort-picked`: Shows the picked part: its article number and name. Present only while a part is picked; no part is picked whenever the page is opened, also after an in-app page change or a reload, or after a partGone answer. Stays after a placeGone-only answer.
  - `sort-count`: Text input (type text, numeric keyboard) for how many to add. Cleared after a successful add and after an answer naming partGone; kept after a 400 or 409 refusal and after a placeGone-only answer; empty whenever the page is opened, also after an in-app page change or a reload.
  - `sort-add`: Submit button of sort-form; removes every sort-error and sort-added, then sends POST /api/counts with the picked place id or null, the picked part id or null, and the count text as typed. On a 404 answer (placeGone and/or partGone) nothing is saved; the page reloads both its places and its parts; a gone place leaves sort-place, which goes back to ''; a gone part leaves sort-matches, is no longer picked and sort-count is emptied; the find text is kept.
  - `sort-error`: One message per reason the add was refused (role alert region), text the server's message, attribute data-code the code. For a 400 refusal in the server's order: place, then part, then count; countOverLimit alone. For a 404 answer only placeGone and/or partGone, placeGone first, nothing else. Shown below sort-form, or beside sort-no-places when the reload left no places; stays until the next press of sort-add or until the page is left.
  - `sort-added`: Confirmation after a successful add: '{article number} in {place name}: now {new count}', e.g. '30147 in Sorting box 3: now 30', the count written like 1,230. Present until the next press of sort-add or until the page is left.
- **Part** at `/parts/{id}`
  - When empty: part-view with part-view-number, part-view-name, part-view-total showing 0, and part-view-no-places; no part-place-row.
  - When filled: part-view with part-view-number, part-view-name, part-view-total and one part-place-row per place holding the part, in place order (see GET /api/places); no part-view-no-places.
  - While loading: No part-view and no part-view-missing.
  - When loading fails: A message (role alert, no test ID) saying the part could not be loaded; no part-view. When the part does not exist (404), only part-view-missing instead.
  - `part-view`: The part's own view.
  - `part-view-number`: The part's article number as saved.
  - `part-view-name`: The part's name as saved.
  - `part-view-total`: The part's total over all places, only the number, written like 1,230; 0 when held in no place.
  - `part-view-no-places`: Text saying the part is in no place yet; present only when no place holds the part.
  - `part-view-missing`: Message (role alert) saying the part does not exist; shown instead of part-view for an unknown id or after a partGone answer.
  - `part-view-message`: Message (role alert) saying the place no longer exists, shown after a correction got a placeGone answer; removed by the next click on part-place-set.
  - `part-place-row`: One row per place holding the part, in place order (see GET /api/places).
    - Told apart by: the place name, in part-place-name
  - `part-place-name`: The place's current name, inside part-place-row.
  - `part-place-count`: The count of the part in that place, only the number, written like 1,230, inside part-place-row.
  - `part-place-set`: Button inside part-place-row that opens part-place-form for that row, closing any other open one unsent.
  - `part-place-form`: Form inside part-place-row to set the count exactly; at most one open on the page. Closes after a successful save, a cancel, or a 404 answer (placeGone or partGone), dropping what was typed. Stays open after a 400 refusal.
  - `part-place-new-count`: Text input (type text, numeric keyboard) in part-place-form, opened with the current count as plain digits; keeps what was typed after a 400 refusal.
  - `part-place-save`: Submit button of part-place-form; sends PUT /api/counts/{partId}/{placeId} with the text as typed. On 200 the form closes and the view shows the returned part (a count of 0 removes the row). On 404 placeGone the form closes, part-view-message shows and the part is reloaded (the gone place's row disappears). On 404 partGone only part-view-missing shows.
  - `part-place-cancel`: Button in part-place-form that closes it without sending anything.
  - `part-place-error`: Message in part-place-form when the count was refused (400 setCountInvalid); text is the server's message; attribute data-code is the code. Removed when the form is sent again.

### Field limits

- **place name**: required; tidied first: each line break (a Windows CRLF pair counts as one line break) becomes one space, then spaces at the ends are removed (A1), so a name ending in a line break has no trailing space; then at most 100 characters, counted as a person sees them (C2); unique ignoring letter case
- **number to add**: a whole number from 1 to 100,000 written only in digits 0-9 (leading zeros allowed), spaces at the ends ignored
- **count in one place**: at most 1,000,000 pieces of one part in one place; an add that would exceed it is refused
- **count when correcting**: a whole number from 0 to 1,000,000 written only in digits 0-9 (leading zeros allowed), spaces at the ends ignored; 0 removes the part from that place
- **article number**: required; at most 20 characters, counted as a person sees them (C2); unique ignoring letter case (C1)
- **name**: required; at most 100 characters, counted as a person sees them (C2)

### API routes

- `GET /api/places`: Every place as { id, name, pieces }, pieces being the sum of its counts over all parts (0 when it holds nothing), in place order: names compared with accents removed (Unicode decomposition, combining marks dropped) and lower-cased, character by character by code point; ties by the lower-cased name with accents, then the name as saved, then id. So 'box 2' < 'Box 3', 'Oben' < 'Ölkiste' < 'Pappe', 'Abc' < 'Äbc' < 'Abd'. The Places page, the sort-place options and a part's places all use this order.
  - 200: Always; an empty array when there are no places.
- `POST /api/places`: Adds a place. Takes JSON { name }. The name is tidied (first each line break, a CRLF pair counting as one, becomes one space; then end spaces are removed) and checked. Returns { id, name, pieces: 0 }. A body that is not a JSON object, or a missing or non-string name, counts as an empty name.
  - 201: The place is saved. Body: the place.
  - 409: Another place has the tidied name, ignoring case. Body { errors: [...] } with placeNameTaken first (existingPlace { id, name }, message naming it), then any other errors. Nothing saved.
  - 400: Any other refusal: placeNameRequired (empty after tidying) or placeNameTooLong (over 100 characters). Body { errors: [ { code, message } ] }. Nothing saved.
- `PUT /api/places/{id}`: Renames a place, keeping its id and its counts. Takes JSON { name }; tidying and checks as POST, the place's own name not counted as taken. Returns { id, name, pieces }.
  - 200: Renamed. Body: the place.
  - 404: No place has this id (checked first). Body { errors: [ { code: 'placeGone', message } ] }. Nothing changes.
  - 409: Another place has the name, ignoring case: placeNameTaken first, as for POST. Nothing changes.
  - 400: placeNameRequired or placeNameTooLong. Nothing changes.
- `DELETE /api/places/{id}`: Removes a place that holds no parts. Takes no body.
  - 204: The place held nothing and is removed.
  - 404: No place has this id. Body { errors: [ { code: 'placeGone', message } ] }.
  - 409: The place still holds parts. Body { errors: [ { code: 'placeNotEmpty', message, pieces } ] }, pieces the total over all parts, the message naming the place and the pieces. Nothing changes.
- `POST /api/counts`: Adds to the count of a part in a place. Takes JSON { placeId: number|null, partId: number|null, count: string (as typed) }. Returns { partId, articleNumber, placeId, placeName, count }, count being the new count of that part in that place. Whether a given place or part exists is checked first.
  - 200: Added. Body as above.
  - 404: A placeId was given but no such place exists, and/or a partId was given but no such part exists (also when one is deleted while adding). Body { errors: [...] } with only placeGone and/or partGone, placeGone first; no placeRequired, partRequired, addCountInvalid or countOverLimit. No count changes.
  - 400: No given id is gone, and each that applies, in this order: placeRequired (no placeId), partRequired (no partId), addCountInvalid (not a whole number from 1 to 100,000 in digits only). Body { errors: [...] }. No count changes.
  - 409: Place, part and count are fine but the new count would exceed 1,000,000. Body { errors: [ { code: 'countOverLimit', message, current } ] }. No count changes.
- `PUT /api/counts/{partId}/{placeId}`: Sets the count of a part in a place exactly. Takes JSON { count: string (as typed) }. 0 removes the part from that place. Checks in this order and reports only the first that fails: the part exists, the place exists, the count. Returns the part as GET /api/parts/{id} does.
  - 200: Set. Body: the part with its new total and places.
  - 404: No such part (partGone, checked first) or no such place (placeGone, checked second); both are checked before the count, so a gone place with an invalid count gives only placeGone. Body { errors: [ { code, message } ] }, one error. Nothing changes.
  - 400: Part and place exist but the count is setCountInvalid: not a whole number from 0 to 1,000,000 in digits only. Nothing changes.
- `GET /api/parts/{id}`: One part as { id, articleNumber, name, photo, total, places: [ { placeId, name, count } ] }, places being those holding the part, in place order (as GET /api/places).
  - 200: The part exists.
  - 404: No part has this id. Body { errors: [ { code: 'partGone', message } ] }.
- `GET /api/parts`: Every part as { id, articleNumber, name, photo, total }, total being the sum of its counts over all places (0 when none); sorted in natural order of article number as before.
  - 200: Always; an empty array when there are no parts.
- `POST /api/parts`: Adds a part (multipart/form-data: articleNumber, name, optional photo). The returned part now also carries total (0).
  - 201: The part is saved.
  - 409: The article number is taken.
  - 400: Any other refusal.
- `DELETE /api/parts/{id}`: Deletes a part with its photo; its counts in every place are deleted with it.
  - 204: The part existed and is deleted with its counts.
  - 404: No part has this id.

## Request "What you own" (merged 2026-12-10, `nightshift/what-you-own-4d84cf`)

### What

The owner keeps a list of their places (sorting boxes, trays, bulk storage). Each part has a count per place. Sorting adds to a part's count in a chosen place, and a correction sets a count to an exact number. The parts list shows each part's total, and a part's own view shows how many are in each place.

### Why

The catalogue only lists which parts exist. The owner wants to know whether a part is there, how many there are and where, and one part can be in several places, such as a sorting box and bulk storage. Done, in the owner's words: "When I sort a new box or kit, I can add to the counts, and when I look up a part I see how many I've got, and where."

### Acceptance statements

- **S1.** The owner can see a list of their places, sorted by name ignoring letter case. When there are no places, the list says there are none yet.
- **S2.** The owner can add a place by giving it a name. Spaces at the ends of the name are removed, and a line break in it becomes a space, before it is checked or saved. A name that is empty after that is refused with a message saying a name is needed, and no place is added.
- **S3.** A place name may be at most 100 characters, counted as a person sees them (an emoji counts as one). A name of 100 characters is accepted. A longer one is refused with a message giving the limit of 100, and nothing is saved.
- **S4.** Place names are unique, ignoring letter case: "Box 3" and "box 3" are the same name. Adding or renaming a place to a name another place already has is refused with a message naming that existing place. This message comes first, even when the name is also wrong in another way. Nothing is saved.
- **S5.** The owner can rename a place, under the same rules as adding one (S2 to S4). Renaming a place to its own name, or the same name in different letter case, is accepted. The counts in the place stay with it under the new name.
- **S6.** The owner can remove a place that holds no parts. First they are asked to confirm, with a question naming the place, and nothing is removed if they decline.
- **S7.** Removing a place that still holds parts is refused. No confirmation is asked first. The message says how many pieces are still in it, in total over all parts. The place and its counts stay unchanged.
- **S8.** Every part that existed before this change starts with nothing in any place and a total of 0. The parts themselves (article number, name, photo) are unchanged.
- **S9.** To add while sorting, the owner first picks a place. Then, for each part, they type text that finds the part, pick the part, type how many, and add. The count of that part in that place goes up by that number. Right after the add, the adding step shows a confirmation naming the part's article number, the place and the new count of that part in that place (for example "30147 in Sorting box 3: now 30"). The typed find text, the picked part and the typed number are then cleared, ready for the next part. The picked place stays picked for the next part, until the owner picks another place or the page is reloaded; after a reload no place is picked.
- **S10.** Finding a part to add to matches parts whose article number or name contains the typed text anywhere, ignoring letter case. Spaces at the ends of the typed text are ignored. When the typed text is empty (or only spaces), no parts are listed and no message about matches is shown. When text is typed and nothing matches, the owner is told no part matches.
- **S11.** When there are no places, adding cannot start: the owner is told to add a place first.
- **S12.** The number added must be a whole number from 1 to 100,000, written in digits only (spaces at the ends are ignored). An empty number, 0, a negative number, a fraction, a number written with a separator, decimal point or exponent (such as "1,000", "10.0" or "1e3"), or anything that is not a number is refused with a message saying a whole number from 1 to 100,000 is needed, and no count changes.
- **S13.** A part's count in one place is at most 1,000,000. An add that would take it above that is refused with a message giving the limit and the current count in that place, and the count stays unchanged.
- **S14.** In a part's own view, for each place that holds the part, the owner can set the count to an exact number, to correct it or to take parts out. The number must be a whole number from 0 to 1,000,000, written in digits only (spaces at the ends are ignored). Anything else (empty, negative, a fraction, a number with a separator, decimal point or exponent, not a number, above 1,000,000) is refused with a message saying a whole number from 0 to 1,000,000 is needed, and the count stays unchanged.
- **S15.** Setting a part's count in a place to 0 means the place no longer holds that part: the place leaves the part's breakdown and no longer counts as holding the part (S7).
- **S16.** The parts list shows each part's total: the sum of its counts over all places, for example 230. A part held in no place shows 0.
- **S17.** A part's own view shows its total and, for each place that holds it, the place's name and the count there (for example "Sorting box 3: 30" and "Bulk storage: 200"), sorted by place name ignoring letter case. A part held in no place shows a total of 0 and no places.
- **S18.** After any change (an add, a correction, or adding, renaming or removing a place), everything shown that it affects shows the new state without the owner reloading the page: the parts list's totals, the part's own view (its counts and place names), the list of places and the places that can be picked for adding.
- **S19.** The places, the adding steps of S9 and the part's own view can be used on a phone-width screen (375 pixels wide) without scrolling sideways.
- **S20.** An add with something missing or wrong is refused and no count changes. Each of these that applies is shown, all at once: no place picked (when places exist, for example after a reload) gives a message saying a place must be picked; no part picked (nothing typed, or text typed but no part chosen from the matches) gives a message saying a part must be picked; a number that S12 refuses gives the S12 message. The limit of S13 is checked only when a place and a part are picked and the number is accepted. What the owner typed and picked is kept after a refusal.

### Decisions

- **D1** (convention A1): Spaces at the ends of a place name are removed, and a line break becomes a space, before it is checked or saved.
- **D2** (convention C2): The 100-character limit counts characters as a person sees them.
- **D3** (convention C3): Places are sorted by name ignoring letter case, in the list and in a part's breakdown.
- **D4** (convention C5): A taken place name is refused with a message naming the existing place, and that message comes first.
- **D5** (convention A2): Removing an empty place asks for confirmation, naming the place.
- **D6** (call): Place names are compared ignoring letter case, so "Box 3" and "box 3" cannot both exist. Why: Would hold for every request: two places differing only by a capital letter would be confused, just like codes under C1.
- **D7** (call): A place name may be at most 100 characters. Why: Ample for any label on a box, and it keeps a stray paste from filling the screen.
- **D8** (call): One add is 1 to 100,000 pieces, and a count in one place is at most 1,000,000. Why: Far above any real box, but low enough to catch a mistyped number with extra digits.
- **D9** (call): A place whose count for a part is set to 0 no longer holds that part. Why: An empty entry is just noise, and the place can then be removed once it is empty.
- **D10** (call): The typed text matches part of an article number or name, ignoring letter case. Why: At the boxes the owner types a few characters of whatever they read on the part or remember of it.
- **D11** (call): Existing parts start with nothing in any place. Why: Nothing about quantity was stored before, so 0 is the only truthful starting point.
- **D12** (call): Phone use is checked at 375 pixels wide, without sideways scrolling. Why: 375 pixels is a common small phone width, and the owner sorts with the phone next to the boxes.
- **D13** (call): With empty find text, no parts are listed and no 'no part matches' message is shown. Why: Would hold for every request: a find box lists results once something is typed; a whole catalogue on a phone helps no one.
- **D14** (call): The picked place is not kept after the page is reloaded; the owner picks it again. Why: Would hold for every request: a choice made on a page lasts while the page is open, and is not stored as a setting.
- **D15** (call): After an add, the adding step shows a confirmation with the part's article number, the place and the new count there. Why: At the boxes the owner looks at the phone right after tapping add, so the proof the add landed belongs where they are looking.
- **D16** (call): After an add, the find text, picked part and number are cleared; the place stays picked. Why: Each add is a different part, so leftovers from the last one only have to be deleted by hand.
- **D17** (call): An add with no place or no part picked is refused with a message saying which is missing, keeping what was typed and picked. Why: Would hold for every request: a missing required choice is refused with a message saying what is missing, without losing what was entered.
- **D18** (call): A count is accepted only as plain digits; separators, decimal points and exponents are refused. Why: Would hold for every request: "1,000" or "1.000" reads differently by country, so only plain digits are unambiguous.
- **D19** (call): Every applicable message about the place, the part and the number is shown at once; the per-place limit is checked only when those are fine. Why: Would hold for every request: a form names everything wrong at once so it is fixed in one go; a limit can only be checked on valid input.
- **D20** (call): Every change, including adding, renaming or removing a place, shows at once everywhere it appears, without a reload. Why: Would hold for every request: a page that shows stale names or numbers after the person's own change makes them doubt it saved.

### Leaves out

- Adding a whole kit's parts at once (the planned feature Kits).
- Comparing a model's parts list with what is owned (the planned feature Can I build it).
- Low-stock warnings.
- Moving parts between places in one step: a move is two corrections by hand.
- A separate "take out" step: taking parts out is done by setting the count to the exact number left.
- A history of changes to counts, and undo.
- Sign-in or access control: the product is used by the owner alone.

### Where it lives

- **T1** Places and counts in the database: `src/StockFisch.Api/Data/Place.cs`, `src/StockFisch.Api/Data/PartCount.cs`, `src/StockFisch.Api/Data/StockFischDb.cs`, `src/StockFisch.Api/Migrations/<timestamp>_AddPlacesAndCounts.cs`, `src/StockFisch.Api/Migrations/<timestamp>_AddPlacesAndCounts.Designer.cs`, `src/StockFisch.Api/Migrations/StockFischDbModelSnapshot.cs`, `tests/StockFisch.Api.Tests/PartsApiFixture.cs`
- **T2** Places API: `src/StockFisch.Api/Places/PlaceRules.cs`, `src/StockFisch.Api/Places/PlacesEndpoints.cs`, `src/StockFisch.Api/Program.cs`, `tests/StockFisch.Api.Tests/PlaceRulesTests.cs`, `tests/StockFisch.Api.Tests/PlacesApiTests.cs`
- **T3** Counts API and totals: `src/StockFisch.Api/Counts/CountRules.cs`, `src/StockFisch.Api/Counts/CountsEndpoints.cs`, `src/StockFisch.Api/Parts/PartsEndpoints.cs`, `src/StockFisch.Api/Program.cs`, `tests/StockFisch.Api.Tests/CountRulesTests.cs`, `tests/StockFisch.Api.Tests/CountsApiTests.cs`, `tests/StockFisch.Api.Tests/PartsApiTests.cs`
- **T4** Menu and Places page: `src/frontend/src/api/places.ts`, `src/frontend/src/App.vue`, `src/frontend/src/router/index.ts`, `src/frontend/src/views/PlacesView.vue`, `src/frontend/src/views/__tests__/PlacesView.spec.ts`
- **T5** Sort page: adding to counts: `src/frontend/src/api/counts.ts`, `src/frontend/src/router/index.ts`, `src/frontend/src/views/SortView.vue`, `src/frontend/src/views/__tests__/SortView.spec.ts`
- **T6** Totals in the parts list and the part's own page: `src/frontend/src/api/parts.ts`, `src/frontend/src/views/PartsView.vue`, `src/frontend/src/views/PartView.vue`, `src/frontend/src/router/index.ts`, `src/frontend/src/views/__tests__/PartsView.spec.ts`, `src/frontend/src/views/__tests__/PartView.spec.ts`

## Request "Apply A6 where it came up" (merged 2026-12-10, `nightshift/apply-a6-where-it-came-up-bb99df`)

### What

The Sort page follows A6 when the part picked on it, the place chosen on it, or both, no longer exist at the moment the person adds: nothing is saved, only the gone item(s) are reported with no field-check messages, the page's lists are reloaded without them, and the count typed for a gone part is dropped. The find text stays.

### Why

In the foreman's sitting #10 the owner decided A6 for every product and asked for it to be applied where it came up. Today the Sort page keeps the count typed for a part that is gone and shows field-check messages next to a gone part or place, which A6 says not to do.

### Acceptance statements

- **S1.** On the Sort page, when the person presses Add and the picked part, the chosen place, or both no longer exist (for example deleted on another device after the Sort page was opened), nothing is changed: no count is saved for any part in any place.
- **S2.** In that case the page shows only one message per gone item: a message that the place no longer exists when the place is gone, a message that the part no longer exists when the part is gone, and both (the place's first) when both are gone. No other refusal message shows with them: none about a missing place or part, an empty or invalid count, or the count limit. This replaces today's behaviour, where such messages could show beside the gone message. Example: with the count field empty, a place chosen and the picked part gone, only the part-gone message shows. Example: with a part picked, count 'abc' and the chosen place gone, only the place-gone message shows.
- **S3.** In that case the page reloads both its places and its parts: a gone place no longer appears among the places to choose from and the place choice goes back to none picked; a gone part no longer appears among the parts listed for the find text and no part is picked any more. An item that still exists stays chosen: when only the part is gone the place stays chosen, and when only the place is gone the part stays picked.
- **S4.** When the picked part is gone (alone or together with the place), the count field is emptied: the count typed for the gone part is dropped. This replaces today's behaviour, where the count is kept after a part-gone answer.
- **S5.** When only the chosen place is gone and the picked part still exists, the count field keeps what was typed.
- **S6.** In every case of S1 the find text stays as the person typed it, and the parts listed for it come from the reloaded parts. Example: with 'Baustein' typed and the picked part 'Baustein 30' gone, the find field still reads 'Baustein' and 'Baustein 30' is no longer listed.
- **S7.** The gone messages stay shown after the reload, until the next press of Add or until the page is left, as the Sort page's refusal messages do now.
- **S8.** When the picked part and the chosen place both still exist, pressing Add behaves as it does now: a refusal (no place chosen, no part picked, invalid count, over the limit) shows its messages as now and keeps the find text and the count.
- **S9.** When the gone place was the last place, so the reload leaves no places, the page shows its no-places state (the message to add a place first, with its link to the Places page, and no adding form), and the gone message(s) of S2 are shown with it until the page is left. Example: the only place 'Sorting box 3' is deleted on another device; on Add the page shows the place-gone message and the add-a-place-first message, and no adding form.

### Decisions

- **D1** (convention A6): Nothing is changed, only the gone item is reported with no field-check messages, every list is reloaded, and typed text kept for the gone item is dropped.
- **D2** (call): The find text is a filter, not text typed for the picked part, so it is kept. Why: Would hold for every request: A4 tells filters apart from typed text, and a search still means something once one of its results is gone.
- **D3** (call): The count is how many of the picked part to add, so it is dropped when the part is gone and kept when only the place is gone. Why: The number counts pieces of one part; with that part still picked it still means the same in another place.
- **D4** (call): The place-gone message comes before the part-gone message. Why: It keeps the order the Sort page already uses for its messages (place, then part, then count).
- **D5** (call): The page shows its no-places state and keeps the gone message(s) shown with it until the page is left. Why: Would hold for every request: a page that empties because its item vanished still says why, or the person sees the form disappear unexplained.

### Leaves out

- Keeping filters, picks and typed text through a reload or navigation (A4); this change acts only on what is in the open page's fields.
- A6 on pages other than the Sort page (Parts, Places, Part); per their entries they already report only the gone item, close the form dropping its typed text, and reload.
- Noticing a gone part or place before Add is pressed; it is found only when the person adds.

### Where it lives

- **T1** Adding answers a gone place or part with only the gone messages: `src/StockFisch.Api/Counts/CountsEndpoints.cs`, `tests/StockFisch.Api.Tests/CountsApiTests.cs`
- **T2** Sort page reloads both lists after a gone answer and drops the gone part's count: `src/frontend/src/views/SortView.vue`, `src/frontend/src/views/__tests__/SortView.spec.ts`
