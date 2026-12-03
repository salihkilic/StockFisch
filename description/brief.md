# StockFisch: brief

A parts inventory for fischertechnik: which parts the owner has, how many, and which sorting box or tray they are in.

## The problem

The owner builds with fischertechnik and has many parts spread over sorting boxes. Finding out whether a part is there, how many there are, and where, means searching by hand.

## The first version

- **Parts:** a catalogue of parts, each with its article number, a name and an optional photo.
- **What the owner has:** a count per part, and the sorting box or tray it is in.

## Next

- **Kits:** a kit's parts list, so adding a bought kit adds its parts at once.
- **Can I build it:** paste a model's parts list and see what is missing.

## Left out

Importing a parts catalogue from outside. The catalogue grows from what the owner enters.

## Constraints

- Used by the owner alone, at home, on a computer and on a phone next to the sorting boxes.
- Built in the factory's first stack: Vue, .NET and PostgreSQL, deployed to dev by the factory.
