---
title: "MCP chart server: let an AI agent draw charts"
description: "Let an AI agent draw charts. The MatPlotLibNet MCP server renders any chart type to PNG, SVG or PDF from a JSON spec, over stdio."
---

# MCP server — charts for an AI agent

> **Install:** `dotnet tool install --global MatPlotLibNet.Mcp`

`MatPlotLibNet.Mcp` is a [Model Context Protocol](https://modelcontextprotocol.io) server. It is a .NET tool that an
MCP host (Claude Code, Claude Desktop, VS Code) starts over stdio. Through it, a model can render this library's
charts and look at the result.

## Install

The package is a .NET tool. The .NET 10 SDK resolves and runs it, so there is nothing to install by hand.

```json
{
  "servers": {
    "MatPlotLibNet.Mcp": {
      "type": "stdio",
      "command": "dnx",
      "args": ["MatPlotLibNet.Mcp", "--yes"]
    }
  }
}
```

For Claude Code, run `claude mcp add matplotlibnet -- dnx MatPlotLibNet.Mcp --yes`.

There are two optional settings. `MATPLOTLIBNET_MCP_OUTPUT_ROOT` is the only directory `save_chart` may write under.
It defaults to the system temp directory. `MATPLOTLIBNET_FONTS` names font files, or directories of font files,
separated by `;`. The server registers them when it starts, so a chart can use a script that the bundled font lacks
(Devanagari, Thai, Chinese). Arabic and Hebrew work without it. See [International text](international-text.md).

## The five tools

| tool | what it does |
|---|---|
| `render_chart(spec, format)` | renders the spec and returns a PNG the model can see, with a text summary beside it |
| `save_chart(spec, path, format, overwrite)` | writes PNG, SVG or PDF to a file and returns the path it wrote |
| `chart_data_table(spec)` | returns the chart's data twice: markdown tables to read, and the same values as structured content to compute with |
| `list_chart_types()` | lists the chart types a spec may name; a chart built in one call (a Pareto, a ridgeline, a calendar heatmap …) is not a type of its own, see [below](#a-chart-built-in-one-call-travels-as-its-parts) |
| `describe_chart_schema(seriesType)` | describes the fields of a spec, or of one chart type, with a worked example |

SVG and PDF are not returned inline, because a single SVG of a normal chart is tens of thousands of characters of
the model's context. `save_chart` writes them to a file instead.

Each tool also tells the host what it does to the machine it runs on, which is what decides whether a host runs it
without asking. Four of the five change nothing at all, so they are marked read-only. `save_chart` writes a file,
and with `overwrite: true` it replaces one, so it is marked as changing things and as able to destroy something.
None of the five reaches out to the internet or to anything else outside its own arguments. Left unsaid, the
protocol assumes the opposite on both counts, so a host would warn about a tool that only draws a picture.

## The spec

A spec is the library's own figure JSON. It is the same document that `figure.ToJson()` writes and
`ChartSerializer.FromJson` reads. Because there is one definition of a chart, an agent can ask for any chart the
library draws.

```json
{
  "width": 800,
  "height": 600,
  "title": "Revenue",
  "subPlots": [
    {
      "xAxis": { "label": "Quarter" },
      "yAxis": { "label": "€M" },
      "series": [
        { "type": "line", "xData": [1, 2, 3, 4], "yData": [12, 18, 15, 22], "label": "2026", "color": "steelblue" }
      ]
    }
  ]
}
```

The same JSON in C#:

```csharp
using MatPlotLibNet;
using MatPlotLibNet.Styling;

string spec = Plt.Create()
    .WithSize(800, 600)
    .WithTitle("Revenue")
    .AddSubPlot(1, 1, 1, ax => ax
        .SetXLabel("Quarter")
        .SetYLabel("€M")
        .Plot([1, 2, 3, 4], [12, 18, 15, 22], s => { s.Label = "2026"; s.Color = Color.FromName("steelblue"); }))
    .Build()
    .ToJson(indented: true);
```

That is the fastest way to learn the format. Build the chart you want with the fluent API, print its JSON, and hand
that JSON to the model.

### A chart built in one call travels as its parts

`Pareto`, `Ridgeline`, `CalendarHeatmap`, `BumpChart` and the other verbs that build a chart in one call add
ordinary series (bars, lines, areas, a heatmap, a scatter) with the ticks and limits the chart needs. Their JSON is
those parts and names no verb: a Pareto chart is a bar series and a line on the right-hand axis, a ridgeline one
area per ridge with the group names as the Y axis' ticks. The server renders such a document like any other, and a
spec that names a verb as its `type` (`"type": "pareto"`) is refused like any type the server does not list. To hand
a model one of these charts, build it in C# and print its JSON, as above.

### What the figure draws itself

Beside its subplots a figure can carry `texts` (a text at fractions of the figure from its bottom-left corner, with its
font, colour, alignments and rotation), `images` (rows of values drawn one pixel each, with a colour map, a normaliser and
offsets in pixels) and a `legend` for the series of every subplot; an inset can carry a `zoomIndicator`. The server checks
each like any other field (the alignments, the legend position and the line style by name) and `describe_chart_schema`
lists their fields.

```json
{
  "width": 600, "height": 200,
  "texts": [ { "text": "No data for this week", "x": 0.5, "y": 0.5, "alignment": "Center" } ]
}
```

### A spec with no series

A spec with no series is drawn when it has something of its own to show: a text or an image on the figure, a patch on any
subplot, or an overlay on a Cartesian subplot (an annotation, a reference line, a span, a trendline, a level, a Fibonacci
retracement or a buy or sell signal), an inset with bounds asked in turn. A figure legend, a colour bar, an axis break or a
linked axis alone describes series that are not there, so such a spec, and a polar, 3-D or ternary subplot whose only
overlays are not patches, is refused as having nothing to draw, and the refusal names what would do.

### Shapes and an axis in another unit

A subplot carries its shapes as `patches` (matplotlib's patches: see [Shapes](patches.md)), each told apart by `type`
(`rectangle`, `polygon`, `arrow`, `circle`, `ellipse`, `wedge`, `arc`) with its geometry in data units, a point written
`{"dataX": …, "dataY": …}`. An axis carries a link to the primary axis as `link` (matplotlib's `secondary_xaxis` and
`secondary_yaxis`: see [linked axes](linked-axes.md)), by `type` (`linear`, `reciprocal`, `logarithm`, `power`) with its
numbers. The server checks the kind of each, and a patch's `edgeLineStyle`, `hatch` and an arrow's `shape`, by name at
every place it stands, an inset included, and `describe_chart_schema` lists the fields each kind adds. This spec draws a
shaded zone and an arrow with no series, and puts degrees Fahrenheit on the right of an axis in degrees Celsius:

```json
{
  "width": 640, "height": 400,
  "subPlots": [
    {
      "xAxis": { "min": 0, "max": 10 },
      "yAxis": { "label": "°C", "min": 0, "max": 40 },
      "secondaryYAxis": { "label": "°F", "link": { "type": "linear", "scale": 1.8, "offset": 32 } },
      "patches": [
        { "type": "rectangle", "anchor": { "dataX": 2, "dataY": 5 }, "width": 4, "height": 20, "alpha": 0.4, "label": "zone" },
        { "type": "arrow", "start": { "dataX": 7, "dataY": 30 }, "dx": -1, "dy": -5, "width": 0.2 }
      ]
    }
  ]
}
```

A subplot also writes the cell `AddSubPlot(rows, cols, index)` gave it as `subplot` (`rows`, `cols`, `index`) when the
figure's grid has more than one cell, and its buy and sell markers as `signals`. The server checks the direction of a
signal, an axes' `coordinateSystem`, the `position` of a spine (in any case: `"DATA"` is read as `data`), a theme's
`defaultLegendPosition` and the `hatch` of a node of a tree by name, where a misspelt one used to be ignored.

### A map

The server carries the Geo package, so a spec can draw a map (see [Maps](geographic.md)). A map is a `geo_polygon` series
whose `packageData` names the projection and the features: a built-in Natural Earth set by its `source`
(`ne_110m_admin_0_countries` for the countries, `ne_110m_coastline` for the coastlines, `ne_110m_admin_0_boundary_lines_land`
for the borders between countries on land), or a GeoJSON `FeatureCollection` of
your own as `features`. A projection that takes numbers gets them by their PROJ names, in degrees:
`{"name": "Orthographic", "parameters": {"lat_0": 50, "lon_0": 10}}`. The fill is `color`, the outline `edgeColor` and
`lineWidth`, and a choropleth's `values` (one per feature) go through `colorMapName`. A projection, a source or a number the
Geo package does not know is refused with its place and the names it accepts, where the library would leave the map out.
`describe_chart_schema` for `geo_polygon` lists them all. This spec draws the countries and the coastlines on a Robinson map,
without the axes' frame and ticks, as `WithProjection` leaves a map in code:

```json
{
  "width": 800, "height": 420,
  "title": "Countries",
  "subPlots": [
    {
      "xAxis": { "majorTicks": { "visible": false } },
      "yAxis": { "majorTicks": { "visible": false } },
      "spines": { "top": { "visible": false }, "bottom": { "visible": false }, "left": { "visible": false }, "right": { "visible": false } },
      "series": [
        { "type": "geo_polygon", "label": "Land", "color": "#2d5a27", "edgeColor": "white", "lineWidth": 0.3,
          "packageData": { "projection": { "name": "Robinson" }, "source": "ne_110m_admin_0_countries" } },
        { "type": "geo_polygon", "label": "Coastlines", "edgeColor": "navy",
          "packageData": { "projection": { "name": "Robinson" }, "source": "ne_110m_coastline" } }
      ]
    }
  ]
}
```

## It refuses before it renders

`FromJson` is a round-trip reader for the library's own writer. It drops an unknown series type, skips an unknown
property and leaves out a misspelled enum value with only a diagnostic, because a newer document must still load in an older build. When a
model wrote the document, that lenience turns every typo into a blank chart that is reported as a success. So the
server validates the document before it renders, and the error message names the field:

| what the model wrote | what it gets back |
|---|---|
| `"type": "lien"` | `'lien' at $.subPlots[0].series[0].type is not a chart type this server lists — did you mean 'line'?` |
| `"type": "Line"` | the same message, with `'line'`; the serializer's lookup is case-sensitive |
| `"x": [...]` | `Unknown field 'x' at $.subPlots[0].series[0]. describe_chart_schema lists the fields a spec accepts.` |
| `"scale": "logarithmic"` | `'logarithmic' … is not an accepted value; accepted: Linear, Log, SymLog, Logit, Date.` |
| `"color": "reddish"` | `'reddish' … is not a colour the library knows: use a CSS4 colour name or #RRGGBB.` |
| `"type": "circel"` on a patch | `'circel' at $.subPlots[0].patches[0].type is not an accepted value; accepted: rectangle, polygon, arrow, circle, ellipse, wedge, arc.` |
| `"type": "linnear"` on a link | `'linnear' at $.subPlots[0].secondaryXAxis.link.type is not an accepted value; accepted: linear, reciprocal, logarithm, power.` |
| `xData` of 3, `yData` of 1 | `The 'line' series at $.subPlots[0].series[0] was refused: x has 3 values and y has 1; there must be one value of y for each value of x. (Parameter 'y')` |
| a `surface` of 2 rows over 3 `yData` and 3 `xData` | `The 'surface' series at $.subPlots[0].series[0] was refused: Array lengths must match. The values have 2 rows and 3 columns; the axes give 3 y and 3 x values.` |
| no `width` | rendered at the library default, 800×600 |
| `"width": 16000` | `'width' must be between 1 and 4000 … the picture goes into a context window.` |
| `"dpi": 600` on an 800×600 spec | `'dpi' 600 draws the picture 5000 by 3750 pixels (width and height times dpi / 96); the ceiling is 4000 by 4000 …` |

A spec's `dpi` sizes the PNG it renders, as `WithDpi` does in code: 800×600 at 192 dpi is a 1600×1200 PNG with the
same layout. SVG and PDF ignore it.

Colour names go through the library's own CSS4 table, and `#f00` is expanded, so a model may write `"red"`,
`"CornflowerBlue"` or `#6495ED`.

## What comes back

`render_chart` returns two blocks: the PNG, and a summary of what was drawn.

```
"Revenue" — 800×600, 1 subplot, 1 series
  · line "2026", 4 points, x 1…4, y 12…22
```

The ranges come from the same `ComputeDataRange` call the renderer makes to place the axes, so the text and the
picture cannot disagree. A count is left out rather than guessed. A pie, for example, has slices, not points.

`chart_data_table` returns the values, which the PNG cannot give. A model can see that a line rises, but it cannot
read the value 18.4 off the picture. The tool returns the figure's own data tables as markdown. There is one table
per group of series that share an x, captioned with the chart's name:

```
**Revenue**

| Quarter | 2026 |
| --- | --- |
| 1 | 12 |
| 2 | 18 |
| 3 | 15 |
```

The tables come from the same `figure.ToDataTables()` call that every other host serves (see the
[accessibility page](accessibility.md)), so the numbers a model reads and the table a screen reader reads are the
same data. The same tables come back a second time beside the markdown, as structured content, so a model
that wants to add a column up does not have to parse a pipe table back into numbers first:

```json
{
  "tables": [
    {
      "caption": "Revenue",
      "columns": [
        { "header": "Quarter", "kind": "number", "axis": "x" },
        { "header": "2026", "kind": "number", "axis": "y" }
      ],
      "rows": [[1, 12], [2, 18], [3, 15]]
    }
  ]
}
```

A column says what it holds — `number`, `date` or `text` — and which axis its values are positions on. The two
forms differ deliberately in one place: markdown is for reading, so a date is spelled the way a person reads it,
while this is for a machine, so a date is written out in full as `2026-09-12T12:00:00.000`, which sorts correctly
as text. A chart with more rows than the server's row ceiling is refused. The refusal gives the row count, the
ceiling and the way around it: call `save_chart`, then read the file. A table is text, and text takes up the
model's context.

## One thing worth knowing

**The SVG this server writes carries glyph outlines, not `<text>`.** The PNG backend is loaded in the same
process, and it installs a glyph-path provider, so text is drawn with the library's own embedded font everywhere.
The SVG is self-contained and identical to the PNG, but it is not machine-readable as text.

Every chart type is available through the spec.

`list_chart_types` lists every registered type. A type lands in a second, "not available" section again only on the
day its JSON reader builds a placeholder instead of reading the document — the way several used to, until the
library's JSON round-trip work gave each of them a real reader.
