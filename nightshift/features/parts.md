# Parts

Built by the request "Parts Catalogue", merged on 2026-12-04 from the branch `nightshift/parts-catalogue-87a539`. Nightshift writes this file in the same merge as the change it describes, from the spec and the plan the owner approved.

## What it does

A catalogue of fischertechnik parts. The owner adds a part with an article number, a name and an optional photo, and sees all parts in one list showing article number, name and a small photo, sorted by article number. An article number can be in the catalogue only once.

## Why

The owner has many fischertechnik parts spread over sorting boxes. A catalogue of parts is the base for recording later how many of each they own and where those parts are.

## Acceptance statements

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

## Decisions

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

## Leaves out

- How many of a part the owner has, and the sorting box or tray it is in. That is the next feature, "What you own", which will add a count column to the list.
- Changing or deleting a part, or its photo, after it is added.
- Searching or filtering the list, and sorting it by anything other than article number.
- Showing a part's photo in full size.
- More than one photo per part.
- Signing in. The product is used by the owner alone, so anyone who can open the application can add parts.
- Importing parts from an outside catalogue.

## Interface

### Pages

- **Parts** at `/`
  - `part-form`: The form to add a part.
  - `part-article-number`: Text input for the article number (input type text).
  - `part-name`: Text input for the name (input type text).
  - `part-photo`: File input for one optional photo (input type file). The page sends the chosen file whatever its size. After a refusal it still holds the chosen file, unless photoType or photoTooLarge is among the messages.
  - `part-save`: Button that sends the form. On success the form is emptied, all part-form-error messages are gone and the list reloads.
  - `part-form-error`: One message for each reason a part was refused, shown in the order the server sends them (articleNumberTaken first). Its text is the server's message. All of them are removed as soon as the form is sent again, so none is shown after a successful save.
  - `parts-list`: The table of parts, in natural order of article number. It holds no rows when the catalogue is empty.
  - `parts-empty`: Shown only when the catalogue has no parts; its text is 'No parts yet.'
  - `part-row`: One row per part in parts-list, in the order the server returns.
  - `part-row-number`: The part's article number as saved, inside part-row.
  - `part-row-name`: The part's name as saved, inside part-row.
  - `part-row-photo`: An img inside part-row, only when the part has a photo. Its src is /api/parts/{id}/thumbnail. Its width and height attributes are the kept photo's photo.width and photo.height from GET /api/parts times min(1, 64 / the larger of them), each rounded, at least 1.

### API routes

- `POST /api/parts`: Adds a part. Takes multipart/form-data with fields articleNumber (text), name (text) and an optional file photo of any size. Returns the saved part as JSON { id, articleNumber, name, photo: null | { width, height } }, with article number and name as saved after tidying; width and height are of the kept photo (the shrunk one if it was shrunk), as displayed.
  - 201: The part is saved. Body: the part.
  - 409: The article number, tidied and ignoring case, is already in the catalogue. Body: { errors: [ { code, message, existingPart? } ] }. articleNumberTaken comes first with existingPart { articleNumber, name }, followed by any other errors. Nothing is saved.
  - 400: Any other reason to refuse: articleNumberRequired, articleNumberTooLong, nameRequired, nameTooLong, photoType, photoTooLarge. Same body shape, one error per reason, in that order, also for a file of any size over 10 MB. Nothing is saved.
- `GET /api/parts`: Returns every part as a JSON array of { id, articleNumber, name, photo: null | { width, height } of the kept photo }, sorted by article number in natural order (S17). Characters other than letters and digits compare among themselves by character code (space < hyphen < dot).
  - 200: Always; an empty array when there are no parts.
- `GET /api/parts/{id}/photo`: Returns the kept photo's bytes, either unchanged or shrunk to at most 2,097,152 bytes. Its content type is always that of the uploaded photo (image/jpeg, image/png or image/webp); a shrunk photo keeps its format. Its pixel size is the width and height the part's JSON gives.
  - 200: The part exists and has a photo.
  - 404: No part with this id, or the part has no photo.
- `GET /api/parts/{id}/thumbnail`: Returns the list preview as image/png, fitting within 128 x 128 pixels and never enlarged. The page shows it at no more than 64 x 64.
  - 200: The part exists and has a photo.
  - 404: No part with this id, or the part has no photo.

## Where it lives

- **T1** Parts table and database migrations: `dotnet-tools.json`, `src/StockFisch.Api/StockFisch.Api.csproj`, `src/StockFisch.Api/Data/Part.cs`, `src/StockFisch.Api/Data/StockFischDb.cs`, `src/StockFisch.Api/Data/DesignTimeDbFactory.cs`, `src/StockFisch.Api/Migrations/`, `src/StockFisch.Api/Program.cs`, `src/StockFisch.Api/appsettings.json`, `tests/StockFisch.Api.Tests/HealthTests.cs`
- **T2** Text rules and natural order: `src/StockFisch.Api/Parts/PartText.cs`, `src/StockFisch.Api/Parts/PartErrors.cs`, `src/StockFisch.Api/Parts/NaturalArticleNumberComparer.cs`, `tests/StockFisch.Api.Tests/PartTextTests.cs`, `tests/StockFisch.Api.Tests/NaturalArticleNumberComparerTests.cs`
- **T3** Photo checking, shrinking and preview: `src/StockFisch.Api/StockFisch.Api.csproj`, `src/StockFisch.Api/Parts/PhotoProcessor.cs`, `tests/StockFisch.Api.Tests/PhotoProcessorTests.cs`
- **T4** Parts API: `src/StockFisch.Api/Parts/PartsEndpoints.cs`, `src/StockFisch.Api/Program.cs`, `tests/StockFisch.Api.Tests/DatabaseFactAttribute.cs`, `tests/StockFisch.Api.Tests/PartsApiFixture.cs`, `tests/StockFisch.Api.Tests/PartsApiTests.cs`
- **T5** Parts page: `src/frontend/src/api/parts.ts`, `src/frontend/src/views/PartsView.vue`, `src/frontend/src/views/HomeView.vue`, `src/frontend/src/views/__tests__/HomeView.spec.ts`, `src/frontend/src/views/__tests__/PartsView.spec.ts`, `src/frontend/src/router/index.ts`
