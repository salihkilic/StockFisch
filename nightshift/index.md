# StockFisch: features

One line per feature (design, section 4). Written only by the factory, in the same merge as the change it describes.

| Feature | State | What it does |
| --- | --- | --- |
| Empty application | built | The application in its stack, deployed, showing "No parts yet." |
| Parts | built | A catalogue of parts: article number, name, an optional photo. |
| What you own | built | A count per part, and the sorting box or tray it is in. |
| Kits | planned | A kit's parts list; adding a bought kit adds its parts. |
| Can I build it | planned | A model's parts list compared with what is owned. |

## Pages

Every page the product has, with its address and the feature whose entry describes it. Written by the factory in each merge, from the entries.

- `/`: Parts (feature Parts)
- `/`: Parts (feature What you own)
- `/places`: Places (feature What you own)
- `/sort`: Sort (feature What you own)
- `/parts/{id}`: Part (feature What you own)

Any other address: The application's frame (the StockFisch heading) with nothing under it: there is no not-found page.
