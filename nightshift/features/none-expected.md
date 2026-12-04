# None expected

Built by the request "Footer (throwaway, to be rejected)", merged on 2026-12-04 from the branch `nightshift/footer-throwaway-to-be-rejected-070e8b`. Nightshift writes this file in the same merge as the change it describes, from the spec and the plan the owner approved.

## What it does

A footer at the bottom of every page of StockFisch, showing the text "StockFisch: your fischertechnik parts".

## Why

The owner asked for it as a throwaway change to test rolling back: it is meant to be rejected at its result gate.

## Acceptance statements

- **S1.** Every page the application shows has a footer with exactly the text "StockFisch: your fischertechnik parts". This includes the page with no parts ("No parts yet."), every page of the parts catalogue, and whatever the application shows when an address it does not know is opened.
- **S2.** The footer is below all of the page's other content, on a computer and on a phone-sized screen, and the full text is readable without scrolling sideways.
- **S3.** The footer is text only: it is not a link and does nothing when clicked or tapped, and the page's other content and behaviour are unchanged.

## Decisions

- **D1** (call): The footer comes after the page's content rather than being pinned over it, and fits a phone's width. Why: A footer that covers content or forces sideways scrolling on a phone gets in the way of the parts it sits under.
- **D2** (call): The footer is plain text with no link or action. Why: The request gives only a text, and adding a link would add behaviour nobody asked for.

## Leaves out

- Links, a version number, a year or any other content in the footer.
- Any change to the pages' other content or behaviour, including adding a 'page not found' page where none exists.
- Making the footer text configurable.

## Interface

### Pages

- **Parts catalogue, the only catalogue page. Two states: empty (parts-empty shown, no part-row) and with parts (one part-row per part, parts-empty absent). Only app-footer is new; every other control listed already exists and is unchanged.** at `/`
  - `app-footer`: New. The footer, a <footer> element after all of the page's other content, in document order and on screen (its top is at or below the bottom of part-form, parts-list and parts-empty). Trimmed text exactly "StockFisch: your fischertechnik parts". Contains no link or button; clicking it changes nothing. Shown in both states.
  - `part-form`: Existing, unchanged. The add-part form; submitting it with a valid article number and name adds a part and it appears as a part-row.
  - `part-article-number`: Existing, unchanged. Text field for the article number, in part-form.
  - `part-name`: Existing, unchanged. Text field for the part's name, in part-form.
  - `part-photo`: Existing, unchanged. Optional photo file input, in part-form.
  - `part-save`: Existing, unchanged. The form's submit button; clicking it saves the part.
  - `part-form-error`: Existing, unchanged. One per refusal message after a refused save; carries the error code in its data-code attribute.
  - `parts-list`: Existing, unchanged. The table of parts; always present, with no rows when the catalogue is empty.
  - `part-row`: Existing, unchanged. One table row per part, inside parts-list.
  - `part-row-number`: Existing, unchanged. The part's article number, inside a part-row.
  - `part-row-name`: Existing, unchanged. The part's name, inside a part-row.
  - `parts-empty`: Existing, unchanged. The text "No parts yet.", shown only when the catalogue has no parts (after loading succeeded); absent otherwise.
- **Unknown address, such as /no-such-page: the app frame with an empty page area (no not-found page exists)** at `/no-such-page`
  - `app-footer`: The same footer, shown in the frame; trimmed text exactly "StockFisch: your fischertechnik parts". No link or button.

### API routes

- `GET /api/parts`: Existing, unchanged. Returns all parts as a JSON array of { id, articleNumber, name, photo: { width, height } | null }, sorted by article number.
  - 200: Always; an empty array when there are no parts.
- `POST /api/parts`: Existing, unchanged. Adds a part from a multipart/form-data body with fields articleNumber, name and optional photo; returns the created part as in GET, or { errors: [{ code, message }] }.
  - 201: The part was saved.
  - 409: The article number, ignoring case, is already taken (articleNumberTaken first among the errors).
  - 400: Any other refusal: a missing or too long article number or name, a wrong photo type or too large photo, or a body that is not multipart/form-data.

## Where it lives

- **T1** Footer in the app frame: `src/frontend/src/App.vue`, `src/frontend/src/assets/main.css`, `src/frontend/src/__tests__/App.spec.ts`
