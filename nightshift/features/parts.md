# Parts

Nightshift writes this file in the same merge as each change to the feature: from the spec and the plan the owner approved, and a line under Changes for each light change. "What it does" and "Interface" are the feature as it is now; each request that built or changed it keeps its own section below them, the newest last.

## What it does

A catalogue of fischertechnik parts. The owner adds a part with an article number, a name and an optional photo, and sees all parts in one list showing article number, name and a small photo, sorted by article number. An article number can be in the catalogue only once.

From the parts list, the owner can edit a part (change its article number, name and photo, including removing the photo) or delete it after confirming.

Part photos are processed with a freely licensed image library that needs no key, instead of ImageSharp; the photo rules and what the owner sees are unchanged, a cut-off photo or one of more than 100 million pixels is refused, and a sideways phone photo's preview shows upright.

## Interface

The feature as it is now, after every request below: its pages and addresses, what each page shows in each state, the test IDs of its controls, its field limits and its API routes.

### Pages

- **Parts** at `/`
  - When empty: `part-form` and an empty `parts-list` (no `part-row`), with `parts-empty` saying 'No parts yet.'
  - When filled: `part-form` and `parts-list` with one `part-row` per part, in natural order of article number; no `parts-empty`.
  - While loading: `part-form` and an empty `parts-list` (no `part-row`); neither `parts-empty` nor the load-failed message.
  - When loading fails: `part-form`, an empty `parts-list`, and a message (role alert, no test ID) saying the parts could not be loaded; no `parts-empty`.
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

### Field limits

- **article number**: required; at most 20 characters, counted as a person sees them (C2), after spaces at the ends are removed and a line break becomes a space (A1); unique ignoring letter case (C1)
- **name**: required; at most 100 characters, counted as a person sees them (C2), after spaces at the ends are removed and a line break becomes a space (A1)
- **photo**: optional. A photo field of 0 bytes with no file name counts as no photo sent. Any other photo file must be a readable JPEG, PNG or WebP judged by its contents (not its name or declared type), of an accepted variant (see 'photo variants'), complete (not cut off anywhere, in any frame), with no PNG chunk failing its checksum, its first frame decoded without error by the image library, at most 10,485,760 bytes and at most 100,000,000 pixels (stored width × height). A 0-byte file with a file name is photoType.
- **photo variants**: JPEG: accepted when readable if Huffman-coded baseline, extended or progressive (first frame marker SOF0, SOF1 or SOF2) with 8 bits per sample, in greyscale, YCbCr, CMYK or YCCK colour. Any other JPEG kind is photoType: arithmetic-coded, lossless, hierarchical (SOF3, SOF5-7, SOF9-11, SOF13-15), or 12-bit. PNG: every colour type (greyscale, truecolour, palette, greyscale with alpha, truecolour with alpha) at every bit depth the PNG standard allows for it (1, 2, 4, 8, 16), interlaced or not, still or animated. WebP: lossy or lossless, with or without alpha, still or animated.
- **bytes after the picture**: A complete JPEG, PNG or WebP followed by extra bytes is accepted, and the extra bytes are not judged. Extra bytes means anything after the EOI marker that ends the JPEG's image, after the PNG's IEND chunk, or beyond the length the WebP's RIFF header declares (for example a phone motion photo's appended video). The 10,485,760 and 2,097,152 byte limits count the whole file, extra bytes included. A photo of at most 2,097,152 bytes is kept byte for byte with them; a shrunk photo leaves them out.
- **photo errors**: At most 10,485,760 bytes: photoType when any of the photo rules fails, else none. Over 10,485,760 bytes only the first bytes are looked at, as before this change: photoType then photoTooLarge when they are not a JPEG, PNG or WebP signature (for example a 12 MB PDF); photoTooLarge alone when they are, even if the file is cut off, damaged, of a refused variant or over 100,000,000 pixels.
- **orientation mark**: The EXIF orientation tag (0x0112, values 1-8, mirrored ones included) counts the same in all three formats: in a JPEG's APP1 'Exif' segment, in a PNG's eXIf chunk, and in a WebP's EXIF chunk. No other metadata (XMP, PNG text chunks) turns a photo. A missing, malformed or out-of-range value means upright as stored.
- **animated photo**: An animated WebP or PNG must be complete in every frame (cut off anywhere is photoType) and, for PNG, every chunk's checksum must be right; of the image data only the first frame is decoded, so damage inside a later frame of a complete animated WebP is not judged. Reported width and height, the preview and a shrunk photo come from the first frame. At most 2,097,152 bytes it is kept byte for byte (still animated); larger, it is shrunk to a still image of the first frame.
- **kept photo**: a photo of at most 2,097,152 bytes is kept byte for byte; a larger one is shrunk to at most 2,097,152 bytes in its own format, with upright pixels and no orientation mark.
- **preview**: The preview the owner sees (S9) is the img part-row-photo or part-edit-current-photo, sized by its width and height attributes: the upright photo scaled to fit 64 × 64, never enlarged, smaller side rounded half up, at least 1. The preview file behind it (GET /api/parts/{id}/thumbnail) is, as before this change, a PNG of the upright photo fitting 128 × 128 with the same rule, so it stays sharp on dense screens; checks of S9's size read the img attributes, not the file's pixels.

### API routes

- `POST /api/parts`: Adds a part. Takes multipart/form-data: articleNumber, name, optional file photo (any file name and declared type; judged by contents; a photo field of 0 bytes with no file name counts as no photo). Returns { id, articleNumber, name, photo: null | { width, height, version }, total }; width and height are the kept photo's as it shows upright.
  - 201: The part is saved. Body: the part.
  - 409: The article number is taken: articleNumberTaken first, then any other errors. Nothing saved.
  - 400: Any other refusal, one error per reason in this order: articleNumberRequired, articleNumberTooLong, nameRequired, nameTooLong, photoType, photoTooLarge. Photo errors as in the 'photo errors' limit: at most 10,485,760 bytes, photoType covers not a JPEG/PNG/WebP by content, a refused variant, a named 0-byte file, cut off, a bad PNG checksum, a decoding error, or over 100,000,000 pixels. Messages as before. Nothing saved.
- `GET /api/parts`: Changed: each part's photo is now null | { width, height, version }, version being a whole number that changes whenever the part's photo is replaced or removed (0 for a part added with a photo). Otherwise as before: every part as { id, articleNumber, name, photo }, sorted in natural order of article number.
  - 200: Always; an empty array when there are no parts.
- `GET /api/parts/{id}/photo`: Changed: accepts and ignores any query string and is sent with Cache-Control: no-cache. Otherwise as before.
  - 200: The part exists and has a photo; the current one.
  - 404: No part with this id (also after a delete), or the part has no photo (also after a removal).
- `GET /api/parts/{id}/thumbnail`: The part's preview file as stored, image/png. For a photo added or replaced after this change: the photo as it shows upright, fitting within 128 × 128 pixels (larger side 128, or the photo's own if smaller; smaller side rounded half up, at least 1), so 4000 × 3000 gives a 128 × 96 file. The page draws it at the 64 × 64 fit (see the 'preview' limit). A preview saved before is served unchanged. Cache-Control: no-cache; ignores any query string.
  - 200: The part exists and has a photo.
  - 404: No such part, or the part has no photo.
- `PUT /api/parts/{id}`: Edits a part. Takes multipart/form-data: articleNumber, name, optional file photo, optional removePhoto. A photo file replaces the photo under the same rules as POST (a 0-byte photo field with no file name counts as none); removePhoto 'true' removes it; else the photo, preview, width, height and version are kept unchanged, byte for byte. Returns the part as POST does; version goes up by one when the photo is replaced or removed.
  - 200: The part exists and passes every check; saved. Body: the part.
  - 404: No part has this id: { errors: [ { code: 'partGone', message } ] } only. Nothing changes.
  - 409: The article number belongs to another part: articleNumberTaken first. Nothing changes.
  - 400: Any other refusal, as for POST, including photoType and photoTooLarge. Nothing changes, the photo included.
- `DELETE /api/parts/{id}`: Deletes a part with its photo and thumbnail for good; its article number becomes free. Takes no body.
  - 204: The part existed and is deleted. No body. Its photo and thumbnail then answer 404.
  - 404: No part has this id. Body: { errors: [ { code: "partGone", message } ] }. Nothing changes.

## Request "Parts Catalogue" (merged 2026-12-04, `nightshift/parts-catalogue-87a539`)

### Why

The owner has many fischertechnik parts spread over sorting boxes. A catalogue of parts is the base for recording later how many of each they own and where those parts are.

### Acceptance statements

- **S1.** The owner can add a part by entering an article number and a name, and optionally choosing one photo. After it is saved, the part appears in the parts list, and it is still there after the page is reloaded.
- **S2.** Before the article number and the name are checked and saved, first each line break in them becomes one space (a Windows line break, carriage return followed by line feed, counts as one line break), and then spaces at the ends are removed. So a name typed as "Bolt" followed by a line break is saved as "Bolt", and a field holding only line breaks and spaces counts as empty.
- **S3.** The article number is required. An article number that is empty, or only spaces and line breaks, is refused with a message saying the article number is required, and nothing is saved.
- **S4.** An article number may contain any characters and has at most 20 characters, counted as a person sees them (an emoji counts as one). 20 characters is accepted. 21 or more is refused with a message saying the article number has at most 20 characters, and nothing is saved.
- **S5.** The name is required. A name that is empty, or only spaces and line breaks, is refused with a message saying the name is required, and nothing is saved.
- **S6.** A name has at most 100 characters, counted as a person sees them (an emoji counts as one). 100 characters is accepted. 101 or more is refused with a message saying the name has at most 100 characters, and nothing is saved.
- **S7.** Names don't have to be unique. Two parts with different article numbers can have the same name.
- **S8.** An article number can be in the catalogue only once. Article numbers are compared after S2 and ignoring letter case, so "35a" is the same as "35A". Adding a part whose article number is already in the catalogue is refused, and nothing is saved. The message names the existing part's article number (as it was saved) and its name.
- **S9.** When a part is refused for several reasons at once, a message is shown for each reason. If one of the reasons is an article number already in the catalogue, that message (S8) comes first.
- **S10.** When a part is refused, the article number and name the owner typed stay in the form, and a photo the owner chose stays chosen, so they can correct the mistake without entering everything again. Only a photo that is itself refused (S12, S13) may be cleared.
- **S11.** A part is saved and shown with its article number and name exactly as typed, keeping their letter case (after S2).
- **S12.** A photo must be a JPEG, PNG or WebP image. Any other file, including a file that is not a readable image, is refused with a message saying that only JPEG, PNG and WebP photos are accepted, and nothing is saved.
- **S13.** A photo may be at most 10,485,760 bytes. A photo of exactly 10,485,760 bytes is accepted. A larger photo is refused with a message saying a photo may be at most 10 MB, and nothing is saved.
- **S14.** A photo of more than 2,097,152 bytes is shrunk when the part is saved: its width and height are reduced, keeping its proportions, until the kept photo is at most 2,097,152 bytes. A photo of at most 2,097,152 bytes is kept as it is.
- **S15.** A part can be added without a photo.
- **S16.** The parts list shows every part in the catalogue. For each part it shows the article number, the name, and the photo scaled down to fit within 64 × 64 pixels, with its proportions kept (so its larger side is 64 pixels, or less if the photo itself is smaller). A part without a photo shows no photo, and its article number and name are shown as for any other part.
- **S17.** The parts list is sorted by article number in natural order, smallest first. A run of digits is compared by its number value, so 31982 comes before 130593 and 35A comes before 135A. Everything else is compared character by character, ignoring letter case. Characters other than letters and digits, such as a space, a hyphen or a dot, come before digits and letters, and digits come before letters, so "35-1" comes before "35A" and "1A" comes before "A1". When two article numbers are equal by this comparison (such as "035" and "35"), they are ordered character by character.
- **S18.** When the catalogue has no parts, the parts list shows "No parts yet."

### Decisions

- **D1** (convention C1): Article numbers are compared ignoring letter case for uniqueness, and shown as they were typed.
- **D2** (convention C2): The 20- and 100-character limits count characters as a person sees them, so an emoji counts as one.
- **D3** (convention C3): The non-digit parts of article numbers are compared ignoring letter case when the list is sorted.
- **D4** (convention C5): Refusing a taken article number names the existing part, also when other fields are wrong, and that message comes first.
- **D5** (call): Each line break in article number and name, including a Windows CRLF pair, first becomes one space, and then spaces at the ends are removed. Why: Both are one-line values; a pasted line break or stray space is almost never meant, so one at the end must vanish rather than leave a space.
- **D6** (call): A refused form keeps what the owner typed and the photo they chose, unless the photo itself was refused. Why: Re-entering everything to fix one mistake is a needless chore, especially on a phone.
- **D7** (call): Every refusal shows a message saying what is wrong, one per reason. Why: The owner can only fix what they are told about.
- **D8** (call): Article numbers equal by natural order (such as "035" and "35") are ordered character by character. Why: The list's order must be the same every time it is opened.
- **D9** (call): A file that is not a readable JPEG, PNG or WebP image is refused like a file of another format. Why: A broken photo would show as nothing in the list, so it is better refused when it is added.
- **D10** (call): A part without a photo shows no photo, and its other fields are shown as usual. Why: The photo is optional, so its absence is normal and needs no warning.
- **D11** (call): Characters other than letters and digits sort before digits and letters. Why: A separator such as a hyphen marks a variant of a number, which a person expects right after the plain number, before lettered ones.
- **D12** (call): Where a digit and a letter stand at the same place, the digit comes first. Why: Digits before letters is the order people know from dictionaries, file lists and phone contacts.

### Leaves out

- How many of a part the owner has, and the sorting box or tray it is in. That is the next feature, "What you own", which will add a count column to the list.
- Changing or deleting a part, or its photo, after it is added.
- Searching or filtering the list, and sorting it by anything other than article number.
- Showing a part's photo in full size.
- More than one photo per part.
- Signing in. The product is used by the owner alone, so anyone who can open the application can add parts.
- Importing parts from an outside catalogue.

### Where it lives

- **T1** Parts table and database migrations: `dotnet-tools.json`, `src/StockFisch.Api/StockFisch.Api.csproj`, `src/StockFisch.Api/Data/Part.cs`, `src/StockFisch.Api/Data/StockFischDb.cs`, `src/StockFisch.Api/Data/DesignTimeDbFactory.cs`, `src/StockFisch.Api/Migrations/`, `src/StockFisch.Api/Program.cs`, `src/StockFisch.Api/appsettings.json`, `tests/StockFisch.Api.Tests/HealthTests.cs`
- **T2** Text rules and natural order: `src/StockFisch.Api/Parts/PartText.cs`, `src/StockFisch.Api/Parts/PartErrors.cs`, `src/StockFisch.Api/Parts/NaturalArticleNumberComparer.cs`, `tests/StockFisch.Api.Tests/PartTextTests.cs`, `tests/StockFisch.Api.Tests/NaturalArticleNumberComparerTests.cs`
- **T3** Photo checking, shrinking and preview: `src/StockFisch.Api/StockFisch.Api.csproj`, `src/StockFisch.Api/Parts/PhotoProcessor.cs`, `tests/StockFisch.Api.Tests/PhotoProcessorTests.cs`
- **T4** Parts API: `src/StockFisch.Api/Parts/PartsEndpoints.cs`, `src/StockFisch.Api/Program.cs`, `tests/StockFisch.Api.Tests/DatabaseFactAttribute.cs`, `tests/StockFisch.Api.Tests/PartsApiFixture.cs`, `tests/StockFisch.Api.Tests/PartsApiTests.cs`
- **T5** Parts page: `src/frontend/src/api/parts.ts`, `src/frontend/src/views/PartsView.vue`, `src/frontend/src/views/HomeView.vue`, `src/frontend/src/views/__tests__/HomeView.spec.ts`, `src/frontend/src/views/__tests__/PartsView.spec.ts`, `src/frontend/src/router/index.ts`

## Request "Edit and delete parts" (merged 2026-12-07, `nightshift/edit-and-delete-parts-9b3be9`)

### Why

Once a part is added it can't be corrected or removed, so a typo, a wrong photo or a part entered by mistake stays in the catalogue for good. The owner wants to manage their parts, and a catalogue that can only grow can't be kept correct.

### Acceptance statements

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

### Decisions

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

### Leaves out

- Undoing a delete.
- Deleting several parts at once.
- Counts and sorting boxes: "What you own" isn't built yet; what deleting a part does to its count is for that feature to settle.
- Any change to the rules for adding a part.

### Where it lives

- **T1** Photo version for parts: `src/StockFisch.Api/Data/Part.cs`, `src/StockFisch.Api/Data/StockFischDb.cs`, `src/StockFisch.Api/Migrations/<timestamp>_AddPartPhotoVersion.cs`, `src/StockFisch.Api/Migrations/<timestamp>_AddPartPhotoVersion.Designer.cs`, `src/StockFisch.Api/Migrations/StockFischDbModelSnapshot.cs`, `src/StockFisch.Api/Parts/PartsEndpoints.cs`, `src/frontend/src/api/parts.ts`, `src/frontend/src/views/PartsView.vue`, `tests/StockFisch.Api.Tests/PartsApiTests.cs`, `src/frontend/src/views/__tests__/PartsView.spec.ts`
- **T2** Edit a part in the API: `src/StockFisch.Api/Parts/PartErrors.cs`, `src/StockFisch.Api/Parts/PartsEndpoints.cs`, `tests/StockFisch.Api.Tests/PartsApiTests.cs`, `tests/StockFisch.Api.Tests/PartsApiFixture.cs`
- **T3** Delete a part in the API: `src/StockFisch.Api/Parts/PartsEndpoints.cs`, `tests/StockFisch.Api.Tests/PartsApiTests.cs`
- **T4** Edit form on the parts page: `src/frontend/src/api/parts.ts`, `src/frontend/src/components/PartEditForm.vue`, `src/frontend/src/views/PartsView.vue`, `src/frontend/src/components/__tests__/PartEditForm.spec.ts`, `src/frontend/src/views/__tests__/PartsView.spec.ts`
- **T5** Delete with confirmation on the parts page: `src/frontend/src/api/parts.ts`, `src/frontend/src/views/PartsView.vue`, `src/frontend/src/views/__tests__/PartsView.spec.ts`

## Request "Photo handling without ImageSharp" (merged 2026-12-10, `nightshift/photo-handling-without-imagesharp-a16152`)

### What

Part photos are read, checked, turned upright, shrunk and previewed by a freely licensed image library instead of SixLabors.ImageSharp. What the owner sees and the photo rules stay as they are.

### Why

ImageSharp 3.1.11 has 4 high and 2 moderate published vulnerabilities, and the versions that fix them need a license key from Six Labors to build at all. The owner would rather not depend on that key, so the library is replaced by one with an open license.

### Acceptance statements

- **S1.** The owner can add a part with a photo that is a readable JPEG, PNG or WebP image, and can replace a part's photo with one when editing. The part is saved, and the photo is shown wherever a part's photo was shown before this change: in the parts list, and in the edit form of that part. The full photo can still be fetched for the part. Adding or editing without a photo, keeping a photo, and removing a photo work as before.
- **S2.** Whether a file is a JPEG, PNG or WebP is judged by its contents, not by its file name or the type the browser declares. So a PNG image named photo.jpg is accepted as a PNG, and a text file named photo.jpg is refused as in S3.
- **S3.** A file that is not a readable JPEG, PNG or WebP image is refused, when adding and when editing, with the same error code (photoType) and the same message text as before this change, saying that only JPEG, PNG and WebP photos are accepted. This includes other image formats (such as GIF or BMP), files that are not images (such as a text file), empty files, and JPEG, PNG or WebP files that are damaged or cut off. A file counts as readable only when it is complete and the image library decodes its whole image without reporting an error. A file cut off anywhere is refused, even when only its last few bytes are missing and all of its picture could still be decoded: for example a valid JPEG with its second half missing, a valid PNG missing only its final end chunk, or a valid WebP shorter than the length its header declares. A complete file whose data is damaged is refused when the library reports an error decoding it; for example a PNG whose image data chunk fails its checksum is refused. Nothing is saved: an added part is not created, an edited part stays exactly as it was, including its photo.
- **S4.** A photo of more than 10,485,760 bytes is refused, when adding and when editing, with the same error code (photoTooLarge) and the same message text as before this change, saying a photo may be at most 10 MB, and nothing is saved. A photo of exactly 10,485,760 bytes is judged by the other photo rules as usual. When a part is refused for several reasons, the messages are the same and in the same order as before this change.
- **S5.** After a refused file (S3, S4, S16), StockFisch keeps working: the next request, such as adding a part with a valid photo or opening the parts list, is answered as usual.
- **S6.** A photo of at most 2,097,152 bytes is kept as it is: the full photo fetched for the part is byte for byte the file that was uploaded, including any orientation mark it carries. This holds for JPEG, PNG and WebP alike.
- **S7.** A photo of more than 2,097,152 bytes (up to 10,485,760) is shrunk when the part is saved: the kept photo is a readable JPEG, PNG or WebP image of at most 2,097,152 bytes, smaller in width and height than the uploaded one, with its proportions kept. Proportions are compared as the photos show upright: with the uploaded photo W × H and the kept photo w × h, both |w − W × h / H| ≤ 1 and |h − H × w / W| ≤ 1 hold. Its bytes may differ from what ImageSharp made.
- **S8.** For a photo added or replaced after this change that carries an orientation mark (as a phone photo taken sideways does, for example a JPEG whose EXIF orientation says to rotate it a quarter turn): its preview in the parts list and in the edit form shows it upright, so a phone photo taken in portrait shows taller than wide. When it is shrunk (S7), the kept full photo's pixels are themselves upright and it carries no orientation mark that would turn it again, so it shows upright wherever it is opened. When it is kept as it is (S6), the full photo is the uploaded file with its orientation mark unchanged; whether it then shows upright when opened directly is up to the program that opens it.
- **S9.** The preview of a photo added or replaced after this change, shown in the parts list and in the edit form, is the photo scaled down to fit within 64 × 64 pixels with its proportions kept, as it shows upright: its larger side is 64 pixels, or less if the photo itself is smaller. The smaller side is the exact scaled value rounded to the nearest whole pixel (a half rounds up), and is at least 1 pixel. For example a 4000 × 3000 photo gives a 64 × 48 preview, a 1000 × 999 photo a 64 × 64 one (63.936 rounds to 64), a 1000 × 710 photo a 64 × 45 one (45.44 rounds to 45), and a 40 × 30 photo a 40 × 30 one.
- **S10.** The width and height that StockFisch reports for a photo added or replaced after this change are those of the kept photo as it shows upright: a phone photo stored 4000 × 3000 with a quarter-turn orientation mark, kept as it is, is reported as 3000 wide and 4000 high.
- **S11.** Photos and previews saved before this change are not re-processed, and S8 to S10 apply only to photos added or replaced after it. Each part that had a photo keeps the same full photo, preview, width, height and photo version, byte for byte and number for number, and they show in the parts list and the edit form exactly as before, also when the photo carries an orientation mark. Editing such a part without touching its photo keeps it unchanged; replacing its photo applies S6 to S10 to the new one.
- **S12.** StockFisch no longer uses ImageSharp: no SixLabors package is referenced by the product's projects, directly or through another package.
- **S13.** The library that replaces ImageSharp, and every package it brings in, is published under a permissive OSI-approved open-source license (such as MIT, Apache-2.0 or BSD) and needs no license key: StockFisch builds, its tests pass and it runs in dev with no license key configured anywhere.
- **S14.** The vulnerability check of the product's .NET projects, including packages brought in through other packages (dotnet list package --vulnerable --include-transitive), reports no known vulnerability in the image library or any package it brings in.
- **S15.** Nothing else changes: the photo rules, the error codes and messages, the pages, what they show, and everything about parts other than how their photos are processed stay as they were.
- **S16.** A readable JPEG, PNG or WebP of at most 10,485,760 bytes whose width × height is at most 100,000,000 pixels is accepted and handled by S6 to S10; for example a 10,000 × 10,000 PNG under 10 MB is accepted and shrunk if over 2,097,152 bytes. A photo of more than 100,000,000 pixels is refused like an unreadable file (S3: photoType, same message), and nothing is saved.

### Decisions

- **D1** (call): SkiaSharp (with its Linux native assets) replaces ImageSharp; another openly licensed, key-free library is used only if SkiaSharp can't meet S1 to S16. This is the intake's call, taken over. Why: It is widely used, openly licensed, needs no key, and reads and writes JPEG, PNG and WebP, resizes and handles orientation.
- **D2** (call): Same rules, sizes, codes and messages; a shrunk photo's and a new preview's bytes may differ from ImageSharp's. This is the intake's call, taken over. Why: Two libraries never compress byte for byte alike; what the owner sees is what must not change.
- **D3** (call): A photo's format is judged by its contents, not its file name or declared type. Why: Would hold for every request: names and declared types are easily wrong, while the contents decide whether the image can be read.
- **D4** (call): Kept proportions allow one pixel of rounding on either side: |w − W·h/H| ≤ 1 and |h − H·w/W| ≤ 1, as the photos show upright. Why: Width and height are whole pixels, so an exact ratio is often impossible after shrinking.
- **D5** (call): Reported width, height and the preview's shape are those of the photo as it shows upright. Why: The numbers describe what the owner sees; raw stored dimensions of a sideways photo would contradict the picture.
- **D6** (call): The check includes packages brought in through other packages, not only direct ones. Why: A vulnerability in a native or helper package the image library brings in reaches the photo reader just the same.
- **D7** (call): A JPEG, PNG or WebP cut off anywhere, even only after its image data (such as a missing end chunk), is refused as unreadable. Why: Would hold for every request: a cut-off file means the transfer failed, and uploading again is easy, while one firm line is simpler to keep than a partial one.
- **D8** (call): The preview's smaller side is rounded to the nearest whole pixel, a half up, and is at least 1 pixel. Why: Would hold for every request: rounding to nearest keeps the shape closest to the photo, and a side of 0 pixels can't be shown.
- **D9** (call): Photos saved before the change stay exactly as they are; the upright rules apply only to photos added or replaced from now on. Why: The story's D4 promises saved photos show as they did, and the photo rules were never meant to rewrite stored data.
- **D10** (call): A photo of at most 2 MB is kept byte for byte with its orientation mark; only its preview and reported size are upright, and only a shrunk photo has its pixels turned. Why: Keeping a small photo as uploaded is the existing rule, and the owner sees photos through the preview, which is always upright.
- **D11** (call): A complete file is refused as damaged exactly when the image library reports an error decoding it; a damage the library tolerates is accepted. Why: Would hold for every request: decoders differ in what they tolerate, so the library's own error is the only line both builder and check can rely on.
- **D12** (call): Open means a permissive OSI-approved license such as MIT, Apache-2.0 or BSD, for the library and the packages it brings in. Why: Permissive licenses need no key and put no conditions on the product; SkiaSharp (MIT) and Skia (BSD-3) meet it.
- **D13** (call): Photos of up to 100,000,000 pixels are accepted; larger ones are refused as unreadable (photoType). Why: Would hold for every request: it is above any phone or camera photo under 10 MB, and keeps a tiny crafted file from exhausting memory.

### Leaves out

- Any change to what the owner sees or to the photo rules (formats, the 10 MB limit, the 2 MB shrink threshold, the 64 × 64 preview).
- Re-processing photos already saved: they are kept as they are, also when they carry an orientation mark.
- Rewriting photos of at most 2 MB to turn them upright: they are kept byte for byte.
- Updating ImageSharp to 3.2.1 or 4.x with a Six Labors license key (set aside by the owner).
- Showing a part's photo on the part's own page (/parts/{id}), or in full size anywhere it wasn't shown before.
- New photo formats such as HEIC, AVIF or GIF.
- Fixing vulnerabilities in packages that have nothing to do with photo handling.
- Promising how a complete JPEG or WebP whose data is altered in the middle is judged beyond S3: it is refused when the image library reports a decoding error and accepted when it doesn't, and no check relies on such a file either way.

### Where it lives

- **T1** Add SkiaSharp and make test images without ImageSharp: `src/StockFisch.Api/StockFisch.Api.csproj`, `tests/StockFisch.Api.Tests/TestImages.cs`, `tests/StockFisch.Api.Tests/PhotoProcessorTests.cs`, `tests/StockFisch.Api.Tests/PartsApiTests.cs`
- **T2** PhotoProcessor on SkiaSharp, ImageSharp removed: `src/StockFisch.Api/StockFisch.Api.csproj`, `src/StockFisch.Api/Parts/PhotoProcessor.cs`, `tests/StockFisch.Api.Tests/PhotoProcessorTests.cs`, `tests/StockFisch.Api.Tests/PartsApiTests.cs`, `tests/StockFisch.Api.Tests/TestImages.cs`, `tests/StockFisch.Api.Tests/PackageTests.cs`
