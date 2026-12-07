# Parts

Built by the request "Edit and delete parts", merged on 2026-12-07 from the branch `nightshift/edit-and-delete-parts-9b3be9`. Nightshift writes this file in the same merge as the change it describes, from the spec and the plan the owner approved.

## What it does

From the parts list, the owner can edit a part (change its article number, name and photo, including removing the photo) or delete it after confirming.

## Why

Once a part is added it can't be corrected or removed, so a typo, a wrong photo or a part entered by mistake stays in the catalogue for good. The owner wants to manage their parts, and a catalogue that can only grow can't be kept correct.

## Acceptance statements

- **S1.** Each part in the parts list offers two actions: edit and delete. This changes the built Parts feature, which until now only lets the owner add parts.
- **S2.** Editing a part starts from its current values: its article number and name are filled in, and its current photo is shown (or it shows that the part has no photo).
- **S3.** When an edit is saved, the part keeps its place in the catalogue as the same part, and the parts list then shows the new article number, name and photo, ordered by the list's existing sort rule (so an edited part can move). The change is still there after the page is reloaded.
- **S4.** Saving an edit applies exactly the checks that adding a part applies: article number and name are required, the same length limits apply (counted as a person sees characters, so an emoji counts as one), and a new photo must meet the same photo rules as when adding. Spaces at the ends of the article number and name are removed before checking and saving, and a line break in them becomes a space. An edit that fails a check is refused with the same messages adding gives for that failure, and the part stays exactly as it was.
- **S5.** An article number is taken when another part has the same one, compared ignoring letter case. The part's own article number never counts as taken, so saving it unchanged or with only its letter case changed is accepted, and the article number is then shown as newly typed. Saving an article number taken by another part is refused; the message names that other part's article number and name, and comes first, also when other fields are wrong.
- **S6.** When editing, the owner can keep the photo, replace it with a new one, or remove it. If the owner does nothing with the photo, it is kept. After a removal is saved, the part has no photo and is shown like a part added without one.
- **S7.** A photo that was replaced or removed by a saved edit is no longer shown anywhere for that part. A photo chosen in an edit that was refused or cancelled is not saved.
- **S8.** When an edit is refused, the form keeps everything the owner typed and the photo choice they made: kept, removed, or a newly chosen photo. A newly chosen photo stays chosen and is shown on the form, so saving again after correcting the other fields uses it without the owner picking the file again. This holds unless the refusal is about that photo itself (it breaks the photo rules); then the form need not keep it.
- **S9.** The owner can cancel an edit; the part then stays exactly as it was.
- **S10.** Deleting a part first asks for confirmation; the question names the part's article number and name and says the part can't be brought back. Cancelling leaves the part unchanged.
- **S11.** When the owner confirms a delete, the part and its photo are removed for good: the part is gone from the parts list, also after the page is reloaded, and its photo is no longer available.
- **S12.** After a part is deleted, its article number is free: adding a new part, or editing another part, with that article number is accepted.
- **S13.** Deleting the last part leaves the parts list showing "No parts yet.", as an empty catalogue does today.
- **S14.** Saving an edit to, or confirming the delete of, a part that no longer exists (for example deleted on the phone while open on the computer) changes nothing, and the owner sees a message whose content is that the part no longer exists; its wording is free, and it need not name the part. This is the only message shown for that save: no check of the edited fields (required fields, length limits, photo rules, a taken article number) is reported, even when the fields would fail one. The parts list then no longer shows that part.

## Decisions

- **D1** (convention C1): Article numbers are compared ignoring letter case and shown as typed, also when editing.
- **D2** (convention C2): Length limits count characters as a person sees them.
- **D3** (convention C5): The refusal names the other part and comes first, also when other fields are wrong.
- **D4** (convention A1): Spaces at the ends are removed and a line break becomes a space before checking and saving.
- **D5** (call): Editing applies the same checks as adding, and a part's own article number doesn't count as taken. Why: Would hold for every request: otherwise an edit could save what adding would refuse.
- **D6** (call): Deleting asks for confirmation first, naming the part. Why: Would hold for every request: a delete with no undo is too easy to trigger by mistake, especially on a phone, and naming the item shows which one goes.
- **D7** (call): A refused edit keeps what was typed and the photo choice, including a newly chosen photo unless that photo is what was refused. Why: Would hold for every request: picking the file again after a typo elsewhere punishes the person for a small error, more so on a phone.
- **D8** (call): A photo the owner doesn't touch in an edit is kept. Why: Saving a name fix should never silently lose a photo.
- **D9** (call): A deleted part's article number can be used again. Why: The part is gone for good, so nothing is left that the number could clash with.
- **D10** (call): A replaced, removed or deleted part's photo is gone, not kept somewhere hidden. Why: There is no undo, and a photo nothing points to is just clutter.
- **D11** (call): Acting on a part that was already deleted changes nothing, says the part no longer exists, and the list drops it. Why: The owner uses both phone and computer, so a stale page is a real case, and silently recreating the part would be wrong.
- **D12** (call): Whoever can add parts can edit and delete them; access doesn't change. Why: The product is used by the owner alone, and it has no roles.
- **D13** (call): When the item being saved no longer exists, only that is reported, not the field checks. Why: Would hold for every request: checking fields of something that is gone means nothing, and fixing them couldn't make the save work.

## Leaves out

- Undoing a delete.
- Deleting several parts at once.
- Counts and sorting boxes: "What you own" isn't built yet; what deleting a part does to its count is for that feature to settle.
- Any change to the rules for adding a part.

## Interface

### Pages

- **Parts** at `/`
  - `part-form`: Unchanged, listed so checks can add parts: the form to add a part.
  - `part-article-number`: Unchanged: text input (type text) in part-form for the new part's article number.
  - `part-name`: Unchanged: text input (type text) in part-form for the new part's name.
  - `part-photo`: Unchanged: file input (type file) in part-form for one optional photo; the chosen file is sent whatever its size.
  - `part-save`: Button that sends part-form (POST /api/parts). On success the form is emptied and the list reloads. Changed: sending it also removes part-gone.
  - `part-form-error`: Unchanged: one message in part-form per reason adding was refused, in the server's order (articleNumberTaken first); text is the server's message.
  - `parts-list`: Unchanged: the table of parts, in natural order of article number; no rows when the catalogue is empty.
  - `parts-empty`: Unchanged: shown only when the catalogue has no parts, also after the last part is deleted; its text is 'No parts yet.'
  - `part-row`: Unchanged: one row per part in parts-list, in the order the server returns.
  - `part-row-number`: Unchanged: the part's article number as saved, inside part-row.
  - `part-row-name`: Unchanged: the part's name as saved, inside part-row.
  - `part-row-photo`: Changed: the img inside part-row, only when the part has a photo. Its src is now /api/parts/{id}/thumbnail?v={photo.version}; width and height as before.
  - `part-row-edit`: Button inside each part-row. Click: removes part-gone, closes any open part-delete-confirm and any open part-edit-form (unsent), then opens part-edit-form for that part. Afterwards no part-delete-confirm is present.
  - `part-row-delete`: Button inside each part-row. Click: removes part-gone, closes any open part-edit-form (unsent, the part unchanged) and any open part-delete-confirm, then opens part-delete-confirm for that part. Afterwards no part-edit-form is present. Deletes nothing by itself.
  - `part-edit-form`: The form to edit one part. Present only while an edit is open. At most one part-edit-form or part-delete-confirm exists on the page at any time, never both. Closes after a successful save, a cancel, a part-gone answer, or a click on part-row-delete.
  - `part-edit-article-number`: Text input (type text) in part-edit-form, opened with the part's article number as listed. Keeps what was typed after a refusal.
  - `part-edit-name`: Text input (type text) in part-edit-form, opened with the part's name as listed. Keeps what was typed after a refusal.
  - `part-edit-current-photo`: img in part-edit-form showing the part's saved photo (src /api/parts/{id}/thumbnail?v={photo.version}). Present only when the part has a photo and the choice is keep.
  - `part-edit-no-photo`: Text in part-edit-form saying the part has no photo. Present exactly when saving now would leave the part without a photo: no photo and nothing chosen, or remove chosen.
  - `part-edit-photo`: File input (type file) in part-edit-form. Choosing a file makes it the new photo (choice replace), also after remove; it is sent whatever its size, and the server applies the photo rules. The form holds the file itself; this input need not keep it after a refusal.
  - `part-edit-new-photo`: img in part-edit-form previewing the newly chosen file. Present only while the choice is replace, also after a refusal not about the photo. Dropped after a photoType or photoTooLarge refusal, the choice returning to keep.
  - `part-edit-photo-remove`: Button in part-edit-form, present whenever saving now would leave the part with a photo. Click: drops any new file; choice becomes remove if the part has a saved photo, else keep.
  - `part-edit-photo-keep`: Button in part-edit-form, present when the part has a saved photo and the choice is remove or replace. Click: drops any new file and the choice becomes keep.
  - `part-edit-save`: Submit button of part-edit-form; sends PUT /api/parts/{id}. On 200 the form closes and the list reloads; on 404 the form closes, part-gone shows and the list reloads.
  - `part-edit-cancel`: Button in part-edit-form that closes it without sending anything.
  - `part-edit-error`: One message in part-edit-form per reason an edit was refused, in the server's order (articleNumberTaken first), text is the server's message, attribute data-code is the error code. All removed when the form is sent again. Never shown for partGone.
  - `part-delete-confirm`: In-page confirmation for deleting one part (not a browser dialog). Present only while a delete is being asked. At most one part-delete-confirm or part-edit-form exists on the page at any time, never both. Closes on cancel, on a 204 or 404 answer, or a click on part-row-edit.
  - `part-delete-question`: Text in part-delete-confirm containing the part's article number and name exactly as listed, and saying the part can't be brought back.
  - `part-delete-confirm-yes`: Button in part-delete-confirm that sends DELETE /api/parts/{id}; on 204 or 404 the confirmation closes and the list reloads; on 404 part-gone also shows.
  - `part-delete-cancel`: Button in part-delete-confirm that closes it; nothing is sent and the part is unchanged.
  - `part-delete-error`: Message in part-delete-confirm, only after an unexpected failure (not 204 or 404); the confirmation stays open.
  - `part-gone`: Page message (role alert) outside the edit form, shown after an edit save or delete got 404: its content is that the part no longer exists. Removed by exactly three actions: a click on part-row-edit, a click on part-row-delete, or sending the add form (part-save); nothing else removes it. As every later edit or delete starts with one of those clicks, it is absent after any later edit save, edit cancel, delete or delete cancel.

### API routes

- `POST /api/parts`: Adds a part; unchanged except that photo now carries version. Takes multipart/form-data: articleNumber (text), name (text), optional file photo (sent whatever its size). Returns the saved part as JSON { id, articleNumber, name, photo: null | { width, height, version } }, version 0; id is what PUT, DELETE and the photo routes use.
  - 201: The part is saved. Body: the part.
  - 409: The article number, tidied and ignoring case, is already in the catalogue. Body: { errors: [...] } with articleNumberTaken first (existingPart { articleNumber, name }), then any other errors. Nothing is saved.
  - 400: Any other refusal: articleNumberRequired, articleNumberTooLong (over 20), nameRequired, nameTooLong (over 100), photoType (not a readable JPEG, PNG or WebP), photoTooLarge (over 10,485,760 bytes), one per reason in that order. Nothing is saved.
- `PUT /api/parts/{id}`: Edits a part. Takes multipart/form-data: articleNumber (text), name (text), optional file photo, optional text removePhoto. The photo file is accepted by the server whatever its size so the photo rules can judge it: over 10,485,760 bytes is refused with photoTooLarge and not a readable JPEG, PNG or WebP with photoType, exactly as for POST. A photo file replaces the photo; else removePhoto "true" (ignoring case) removes it; else the photo is kept. Tidying and checks are exactly POST's, with this part's own article number not counted as taken. Returns the part as JSON { id, articleNumber, name, photo: null | { width, height, version } }; version goes up by one when the photo is replaced or removed.
  - 200: The part exists and passes every check; it is saved under the same id. Body: the part.
  - 404: No part has this id (checked before anything else). Body: { errors: [ { code: "partGone", message } ] } and nothing else, whatever the fields. Nothing changes.
  - 409: The article number, tidied and ignoring case, belongs to another part. Body: { errors: [...] } with articleNumberTaken first (existingPart { articleNumber, name } of that other part), then any other errors. Nothing changes.
  - 400: Any other refusal, as for POST: articleNumberRequired, articleNumberTooLong, nameRequired, nameTooLong, photoType, photoTooLarge, one per reason in that order; a non-multipart body gives articleNumberRequired and nameRequired. Nothing changes.
- `DELETE /api/parts/{id}`: Deletes a part with its photo and thumbnail for good; its article number becomes free. Takes no body.
  - 204: The part existed and is deleted. No body. Its photo and thumbnail then answer 404.
  - 404: No part has this id. Body: { errors: [ { code: "partGone", message } ] }. Nothing changes.
- `GET /api/parts`: Changed: each part's photo is now null | { width, height, version }, version being a whole number that changes whenever the part's photo is replaced or removed (0 for a part added with a photo). Otherwise as before: every part as { id, articleNumber, name, photo }, sorted in natural order of article number.
  - 200: Always; an empty array when there are no parts.
- `GET /api/parts/{id}/thumbnail`: Changed: accepts and ignores any query string (the page adds ?v={version}) and is sent with Cache-Control: no-cache. Otherwise as before.
  - 200: The part exists and has a photo; the current one.
  - 404: No part with this id (also after a delete), or the part has no photo (also after a removal).
- `GET /api/parts/{id}/photo`: Changed: accepts and ignores any query string and is sent with Cache-Control: no-cache. Otherwise as before.
  - 200: The part exists and has a photo; the current one.
  - 404: No part with this id (also after a delete), or the part has no photo (also after a removal).

## Where it lives

- **T1** Photo version for parts: `src/StockFisch.Api/Data/Part.cs`, `src/StockFisch.Api/Data/StockFischDb.cs`, `src/StockFisch.Api/Migrations/<timestamp>_AddPartPhotoVersion.cs`, `src/StockFisch.Api/Migrations/<timestamp>_AddPartPhotoVersion.Designer.cs`, `src/StockFisch.Api/Migrations/StockFischDbModelSnapshot.cs`, `src/StockFisch.Api/Parts/PartsEndpoints.cs`, `src/frontend/src/api/parts.ts`, `src/frontend/src/views/PartsView.vue`, `tests/StockFisch.Api.Tests/PartsApiTests.cs`, `src/frontend/src/views/__tests__/PartsView.spec.ts`
- **T2** Edit a part in the API: `src/StockFisch.Api/Parts/PartErrors.cs`, `src/StockFisch.Api/Parts/PartsEndpoints.cs`, `tests/StockFisch.Api.Tests/PartsApiTests.cs`, `tests/StockFisch.Api.Tests/PartsApiFixture.cs`
- **T3** Delete a part in the API: `src/StockFisch.Api/Parts/PartsEndpoints.cs`, `tests/StockFisch.Api.Tests/PartsApiTests.cs`
- **T4** Edit form on the parts page: `src/frontend/src/api/parts.ts`, `src/frontend/src/components/PartEditForm.vue`, `src/frontend/src/views/PartsView.vue`, `src/frontend/src/components/__tests__/PartEditForm.spec.ts`, `src/frontend/src/views/__tests__/PartsView.spec.ts`
- **T5** Delete with confirmation on the parts page: `src/frontend/src/api/parts.ts`, `src/frontend/src/views/PartsView.vue`, `src/frontend/src/views/__tests__/PartsView.spec.ts`
