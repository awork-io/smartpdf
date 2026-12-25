using System.Globalization;
using System.Text;
using SmartPdf.Core.Conformance;
using SmartPdf.Core.Model;

namespace SmartPdf.Gallery;

/// <summary>
/// A project timeline in A4 landscape: a Gantt chart and the task schedule. The grid, weekends, today line,
/// milestones and dependencies are one inline SVG; bars and labels are positioned on top of it.
/// </summary>
internal static class TimelineGanttSample
{
    private const string TaskUri = "https://example.com/projects/website-relaunch/tasks/";

    // Sizes in points. 11 weeks from Monday, October 5 to Sunday, December 20.
    private const double ListWidth = 236;
    private const double DayWidth = 7.1;
    private const int Days = 77;
    private const double ChartWidth = Days * DayWidth;
    private const double AxisHeight = 32;
    private const double RowHeight = 25;
    private const double BarHeight = 14;
    private const double Diamond = 5.5;

    private static readonly DateOnly Start = new(2026, 10, 5);
    private static readonly DateOnly End = new(2026, 12, 18);
    private static readonly DateOnly Today = new(2026, 11, 18);

    private static readonly Color Ink = Color.Parse("#0F172A");
    private static readonly Color Slate = Color.Parse("#475569");
    private static readonly Color Muted = Color.Parse("#64748B");
    private static readonly Color Line = Color.Parse("#E2E8F0");
    private static readonly Color Zebra = Color.Parse("#F8FAFC");
    private static readonly Color PhaseBackground = Color.Parse("#F1F5F9");
    private static readonly Color Indigo = Color.Parse("#4F46E5");

    private static readonly Color Done = Color.Parse("#10B981");
    private static readonly Color DoneFill = Color.Parse("#047857");
    private static readonly Color Active = Color.Parse("#3B82F6");
    private static readonly Color ActiveFill = Color.Parse("#1D4ED8");
    private static readonly Color Upcoming = Color.Parse("#D1FAE5");
    private static readonly Color UpcomingText = Color.Parse("#065F46");
    private static readonly Color Amber = Color.Parse("#F59E0B");

    private static readonly Phase[] Phases =
    [
        new("1", "Discovery & UX",
        [
            new("WEB-1", "Stakeholder interviews", "Mara Klein", new(2026, 10, 5), new(2026, 10, 9), 1) { Label = Placement.Right },
            new("WEB-2", "Content audit & IA", "Jonas Weber", new(2026, 10, 12), new(2026, 10, 23), 1),
            new("WEB-3", "Wireframes & UI kit", "Lea Brandt", new(2026, 10, 26), new(2026, 11, 6), 1),
            Milestone("WEB-4", "UX sign-off", "Mara Klein", new(2026, 11, 6), 1),
        ]),
        new("2", "Engineering",
        [
            new("WEB-5", "CMS setup & model", "Tim Hoffmann", new(2026, 11, 9), new(2026, 11, 20), 0.85),
            new(
                "WEB-6", "Integrate CRM and newsletter sign-up with the new form engine on all 14 landing pages",
                "Tim Hoffmann", new(2026, 11, 23), new(2026, 12, 4), 0),
            new("WEB-7", "Component library", "Sara Yilmaz", new(2026, 11, 9), new(2026, 12, 4), 0.45),
            new("WEB-8", "Page templates & migration", "Jonas Weber", new(2026, 11, 16), new(2026, 12, 4), 0.2),
            Milestone("WEB-9", "Feature freeze", "Sara Yilmaz", new(2026, 12, 4), 0),
        ]),
        new("3", "Launch & QA",
        [
            new("WEB-10", "Accessibility & performance QA", "Lea Brandt", new(2026, 12, 7), new(2026, 12, 11), 0)
            {
                Label = Placement.Left,
            },
            new("WEB-11", "Client acceptance testing", "Mara Klein", new(2026, 12, 9), new(2026, 12, 14), 0)
            {
                Label = Placement.Left,
            },
            Milestone("WEB-12", "Go-live", "Sara Yilmaz", new(2026, 12, 15), 0),
            new("WEB-13", "Hypercare & handover", "Sara Yilmaz", new(2026, 12, 16), new(2026, 12, 18), 0)
            {
                Label = Placement.Left,
            },
        ]),
    ];

    // Finish-to-start dependencies.
    private static readonly (string From, string To)[] Dependencies =
    [
        ("WEB-1", "WEB-2"), ("WEB-2", "WEB-3"), ("WEB-3", "WEB-4"), ("WEB-4", "WEB-5"), ("WEB-5", "WEB-6"),
        ("WEB-8", "WEB-9"), ("WEB-9", "WEB-10"), ("WEB-11", "WEB-12"),
    ];

    public static PdfDocument Create() => new()
    {
        Title = "Website Relaunch 2026 – Project Timeline",
        Language = "en-US",
        Author = "Kundenwerk AG project team",
        Conformance = [ConformanceProfile.PdfA2b, ConformanceProfile.PdfUA1],
        Resources =
        [
            Svg("gantt-grid", Grid()),
            Svg("legend-milestone", """<svg xmlns="http://www.w3.org/2000/svg" width="8" height="8" viewBox="0 0 8 8"><path d="M4 0 8 4 4 8 0 4Z" fill="#F59E0B"/></svg>"""),
            Svg("legend-today", """<svg xmlns="http://www.w3.org/2000/svg" width="8" height="8" viewBox="0 0 8 8"><path d="M4 0V8" fill="none" stroke="#4F46E5" stroke-width="1.4" stroke-dasharray="2.4 1.6"/></svg>"""),
        ],
        Theme = new Theme
        {
            Text = new TextStyle { FontSize = 8, Color = Ink, LineHeight = 1.2 },
            Heading1 = new TextStyle { FontSize = 19, Weight = FontWeight.Bold, Color = Ink, LineHeight = 1.15 },
            Heading2 = new TextStyle { FontSize = 15, Weight = FontWeight.Bold, Color = Ink, LineHeight = 1.2 },
            Styles =
            [
                new("muted", new TextStyle { Color = Muted }),
                new("task", new TextStyle { Color = Ink }),
                new("overline", new TextStyle { FontSize = 7, Weight = FontWeight.Bold, Color = Muted, LetterSpacing = 0.4 }),
                new("bold", new TextStyle { Weight = FontWeight.Bold }),
                new("kpi", new TextStyle { FontSize = 13, Weight = FontWeight.Bold }),
                new("bar", new TextStyle { FontSize = 7, Weight = FontWeight.Bold, Color = Color.White }),
                new("bar-upcoming", new TextStyle { FontSize = 7, Weight = FontWeight.Bold, Color = UpcomingText }),
                new("outside", new TextStyle { FontSize = 7, Color = Slate }),
                new("milestone", new TextStyle { FontSize = 7, Weight = FontWeight.Bold, Color = Color.Parse("#92400E") }),
            ],
        },
        Sections = [GanttSection(), ScheduleSection()],
    };

    private static Section GanttSection() => new()
    {
        Page = Landscape(),
        Footer = Footer(),
        Content = [Header(), new Spacer(10), MetaLine(), new Spacer(8), Gantt()],
    };

    private static PageSetup Landscape() => new()
    {
        Size = PageSize.A4.Landscape(),
        Margin = new Edges { Top = 26, Right = 28, Bottom = 20, Left = 28 },
    };

    private static Row Header()
    {
        var work = Phases.SelectMany(static p => p.Tasks).Where(static t => !t.IsMilestone).ToList();
        var progress = work.Sum(static t => t.Length * t.Progress) / work.Sum(static t => t.Length);
        return new Row(
        [
            new Column(
            [
                new Row(
                [
                    new Box([new Paragraph("WEB · PROJECT") { StyleName = "overline", Style = new TextStyle { Color = Indigo } }])
                    {
                        Style = new BoxStyle
                        {
                            Width = 72, Padding = Edges.Symmetric(2, 7), CornerRadius = 7, Background = Color.Parse("#EEF2FF"),
                        },
                    },
                ]),
                new Spacer(4),
                new Heading(1, "Website Relaunch 2026"),
            ]),
            new Box(
            [
                new Row(
                [
                    Kpi("OVERALL PROGRESS", Percent(progress), new Column([new Spacer(3), Bar(100, 3.5, progress, Indigo, Line)])),
                    Kpi("NEXT MILESTONE", "Dec 4", new Paragraph("Feature freeze") { StyleName = "muted" }),
                    Kpi("GO-LIVE", "Dec 15", new Paragraph($"in {new DateOnly(2026, 12, 15).DayNumber - Today.DayNumber} days") { StyleName = "muted" }),
                ])
                {
                    Gap = 8,
                },
            ])
            {
                Style = new BoxStyle { Width = 376 },
            },
        ])
        {
            Gap = 16,
        };
    }

    private static Box Kpi(string label, string value, BlockNode detail) => new(
    [
        new Paragraph(label) { StyleName = "overline" },
        new Paragraph(value) { StyleName = "kpi" },
        detail,
    ])
    {
        Style = new BoxStyle
        {
            Width = 120,
            Height = 50,
            Padding = Edges.Symmetric(6, 9),
            CornerRadius = 8,
            Border = new Border { Width = 0.75, Color = Line },
        },
    };

    // A rounded track with a fill: the clip rounds the left end of the fill and cuts it square at the right.
    private static Box Bar(double width, double height, double progress, Color fill, Color track) => new(
        progress <= 0
            ? []
            : [new Box([]) { Style = new BoxStyle { Width = width * progress, Height = height, Background = fill } }])
    {
        Style = new BoxStyle { Width = width, Height = height, CornerRadius = height / 2, Background = track, Clip = true },
    };

    private static Row MetaLine() => new(
    [
        new Paragraph(
        [
            new TextRun("Client  ") { StyleName = "muted" },
            new Strong("Kundenwerk AG"),
            new TextRun("      Timeline  ") { StyleName = "muted" },
            new Strong($"{Short(Start)} – {Short(End)}, 2026"),
            new TextRun("      Exported  ") { StyleName = "muted" },
            new Strong($"{Short(Today)}, 2026"),
        ]),
        .. Legend(),
    ])
    {
        Gap = 10,
    };

    private static IEnumerable<BlockNode> Legend()
    {
        BlockNode Item(BlockNode swatch, string label, double width) => new Box(
        [
            new Row([swatch, new Paragraph(label) { StyleName = "muted" }]) { Gap = 4 },
        ])
        {
            Style = new BoxStyle { Width = width },
        };

        BlockNode Square(Color fill, Color? border = null) => new Box([])
        {
            Style = new BoxStyle
            {
                Width = 8,
                Height = 8,
                Margin = new Edges { Top = 1 },
                CornerRadius = 2.5,
                Background = fill,
                Border = border is { } color ? new Border { Width = 0.75, Color = color } : null,
            },
        };

        BlockNode Icon(string name) => new Box([new Image(name) { Alt = AltText.Decorative, Width = 8, Height = 8 }])
        {
            Style = new BoxStyle { Width = 8, Margin = new Edges { Top = 1 } },
        };

        yield return Item(Square(Done), "Done", 34);
        yield return Item(Square(Upcoming, Done), "On track", 46);
        yield return Item(Square(Active), "In progress", 55);
        yield return Item(Icon("legend-milestone"), "Milestone", 49);
        yield return Item(Icon("legend-today"), "Today", 35);
    }

    private static Row Footer() => new(
    [
        new Paragraph("awork Project Timeline · Website Relaunch 2026 · Kundenwerk AG") { StyleName = "muted" },
        .. Legend(),
        new Box([new Paragraph(["Page ", new PageNumber(), " of ", new PageCount()]) { StyleName = "muted", Style = new TextStyle { Align = TextAlign.End } }])
        {
            Style = new BoxStyle { Width = 58 },
        },
    ])
    {
        Gap = 10,
    };

    // The task list and the chart in one rounded card, row by row at the same heights.
    private static Box Gantt() => new(
    [
        new Row(
        [
            TaskList(),
            new Box([new LayerStack(new Image("gantt-grid") { Alt = AltText.Decorative, Width = ChartWidth }) { Foreground = [.. ChartLayer()] }])
            {
                Style = new BoxStyle { Width = ChartWidth },
            },
        ]),
    ])
    {
        Style = new BoxStyle
        {
            Width = ListWidth + ChartWidth + 1.5,
            CornerRadius = 9,
            Border = new Border { Width = 0.75, Color = Color.Parse("#CBD5E1") },
            Clip = true,
        },
    };

    private static Box TaskList()
    {
        var rows = new List<BlockNode>
        {
            ListRow(AxisHeight, Color.White,
            [
                new Paragraph("TASK") { StyleName = "overline" },
                new Box([new Paragraph("OWNER") { StyleName = "overline" }]) { Style = new BoxStyle { Width = 30 } },
                new Box([new Paragraph("DONE") { StyleName = "overline", Style = new TextStyle { Align = TextAlign.End } }]) { Style = new BoxStyle { Width = 28 } },
            ], left: 10, textHeight: 8.4),
        };

        var index = 0;
        foreach (var phase in Phases)
        {
            index++;
            rows.Add(ListRow(RowHeight, PhaseBackground,
            [
                new Paragraph($"{phase.Number} · {phase.Name}") { StyleName = "bold", MaxLines = 1 },
            ], left: 10, textHeight: 9.6));

            foreach (var task in phase.Tasks)
            {
                var background = index++ % 2 == 0 ? Zebra : Color.White;
                rows.Add(ListRow(RowHeight, background,
                [
                    StatusDot(task),
                    new Box([new Paragraph([new Link(task.Title) { Uri = TaskUri + task.Id, StyleName = "task" }]) { MaxLines = 1 }])
                    {
                        Style = new BoxStyle { Margin = new Edges { Top = 3.2 } },
                    },
                    new Box([Avatar(task.Owner)]) { Style = new BoxStyle { Width = 26 } },
                    new Box([new Paragraph(task.IsMilestone ? "—" : Percent(task.Progress)) { StyleName = "muted", Style = new TextStyle { Align = TextAlign.End } }])
                    {
                        Style = new BoxStyle { Width = 28, Margin = new Edges { Top = 3.2 } },
                    },
                ], left: 14, textHeight: 16));
            }
        }

        return new Box([.. rows]) { Style = new BoxStyle { Width = ListWidth } };
    }

    // One row of the list with its hairline below, as high as the matching row of the chart.
    private static Box ListRow(double height, Color background, NodeList<BlockNode> cells, double left, double textHeight) => new(
    [
        new Box([new Row(cells) { Gap = 6 }])
        {
            Style = new BoxStyle
            {
                Height = height - 0.5,
                Background = background,
                Padding = new Edges { Top = (height - 0.5 - textHeight) / 2, Left = left, Right = 8 },
            },
        },
        new Divider { Thickness = 0.5, Color = Line },
    ]);

    // A dot in the colour of the status; milestones have their diamond.
    private static Box StatusDot(Item task) => task.IsMilestone
        ? new([new Image("legend-milestone") { Alt = AltText.Decorative, Width = 7, Height = 7 }])
        {
            Style = new BoxStyle { Width = 7, Margin = new Edges { Top = 4.5 } },
        }
        : new([])
        {
            Style = new BoxStyle
            {
                Width = 7,
                Height = 7,
                Margin = new Edges { Top = 4.5 },
                CornerRadius = 3.5,
                Background = task.Progress >= 1 ? Done : task.Progress > 0 ? Active : Upcoming,
                Border = task.Progress > 0 ? null : new Border { Width = 0.75, Color = Done },
            },
        };

    // The initials of the owner in a circle.
    private static Box Avatar(string owner)
    {
        var (background, text) = owner[0] switch
        {
            'M' => ("#FCE7F3", "#9D174D"),
            'J' => ("#E0F2FE", "#075985"),
            'L' => ("#FEF3C7", "#92400E"),
            'T' => ("#EDE9FE", "#5B21B6"),
            _ => ("#DCFCE7", "#166534"),
        };
        var initials = string.Concat(owner.Split(' ').Select(static part => part[0]));
        return new Box(
        [
            new Paragraph(initials)
            {
                Style = new TextStyle { FontSize = 6.5, Weight = FontWeight.Bold, Color = Color.Parse(text), Align = TextAlign.Center },
            },
        ])
        {
            Style = new BoxStyle
            {
                Width = 16,
                Height = 16,
                CornerRadius = 8,
                Background = Color.Parse(background),
                Padding = new Edges { Top = 4.1 },
            },
        };
    }

    // The labels of the axis, the bars and their labels, row by row from the top.
    private static IEnumerable<BlockNode> ChartLayer()
    {
        foreach (var (name, first) in new[] { ("October 2026", new DateOnly(2026, 10, 5)), ("November", new DateOnly(2026, 11, 1)), ("December", new DateOnly(2026, 12, 1)) })
        {
            yield return At(Day(first) + 5, 4, 70, new Paragraph(name) { StyleName = "bold" });
        }

        for (var week = 0; week < Days / 7; week++)
        {
            var monday = Start.AddDays(7 * week);
            yield return At(Day(monday) + 4, 19.5, 40, new Paragraph(Short(monday)) { StyleName = "muted", Style = new TextStyle { FontSize = 6.8 } });
        }

        var row = 0;
        foreach (var phase in Phases)
        {
            row++;
            foreach (var task in phase.Tasks)
            {
                var top = AxisHeight + (row++ * RowHeight) + ((RowHeight - BarHeight) / 2);
                foreach (var block in task.IsMilestone ? MilestoneLabel(task, top) : TaskBar(task, top))
                {
                    yield return block;
                }
            }
        }
    }

    private static IEnumerable<BlockNode> TaskBar(Item task, double top)
    {
        var (left, width) = (Day(task.From), task.Length * DayWidth);
        var done = task.Progress >= 1;
        var active = task.Progress is > 0 and < 1;
        yield return At(left, top, width, task switch
        {
            _ when done => Bar(width, BarHeight, 1, DoneFill, Done),
            _ when active => Bar(width, BarHeight, task.Progress, ActiveFill, Active),
            _ => new Box([])
            {
                Style = new BoxStyle
                {
                    Height = BarHeight,
                    CornerRadius = BarHeight / 2,
                    Background = Upcoming,
                    Border = new Border { Width = 0.75, Color = Done },
                },
            },
        });

        var style = task.Label != Placement.Inside ? "outside" : done || active ? "bar" : "bar-upcoming";
        var label = new Paragraph([new Link(task.Title) { Uri = TaskUri + task.Id, StyleName = style }])
        {
            MaxLines = 1,
            Style = task.Label == Placement.Left ? new TextStyle { Align = TextAlign.End, FontSize = 7 } : new TextStyle { FontSize = 7 },
        };
        const double OutsideWidth = 130;
        yield return task.Label switch
        {
            Placement.Right => At(left + width + 8, top + 2.8, OutsideWidth, label),
            Placement.Left => At(left - OutsideWidth - 11, top + 2.8, OutsideWidth, label),
            _ => At(left + 6, top + 2.8, width - 10, label),
        };
    }

    private static IEnumerable<BlockNode> MilestoneLabel(Item task, double top)
    {
        var center = Day(task.Due) + (DayWidth / 2);
        var link = new Link($"{task.Title} · {Short(task.Due)}") { Uri = TaskUri + task.Id, StyleName = "milestone" };

        // Near the right edge the label goes to the left of the diamond.
        yield return center > ChartWidth - 100
            ? At(center - 100 - 9, top + 2.8, 100, new Paragraph([link]) { MaxLines = 1, Style = new TextStyle { Align = TextAlign.End, FontSize = 7 } })
            : At(center + 9, top + 2.8, 100, new Paragraph([link]) { MaxLines = 1, Style = new TextStyle { FontSize = 7 } });
    }

    private static Positioned At(double x, double y, double width, BlockNode child) =>
        new(child) { X = x, Y = y, Width = width };

    // The background of the chart: rows, weekends, grid, phase bars, dependencies, milestones and the today line.
    private static string Grid()
    {
        var height = AxisHeight + (RowHeight * (Phases.Length + Phases.Sum(static p => p.Tasks.Length)));
        var svg = new StringBuilder();
        Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{ChartWidth}\" height=\"{height}\" viewBox=\"0 0 {ChartWidth} {height}\">");

        // Rows.
        var rows = new Dictionary<string, (double Middle, Item Task)>(StringComparer.Ordinal);
        var summaries = new List<(double Middle, double Left, double Right)>();
        var row = 0;
        var index = 0;
        foreach (var phase in Phases)
        {
            index++;
            var top = AxisHeight + (row++ * RowHeight);
            Append($"<rect x=\"0\" y=\"{top}\" width=\"{ChartWidth}\" height=\"{RowHeight}\" fill=\"#F1F5F9\"/>");
            summaries.Add((top + (RowHeight / 2), Day(phase.Tasks.Min(static t => t.From)), Day(phase.Tasks.Max(static t => t.Due)) + DayWidth));
            foreach (var task in phase.Tasks)
            {
                top = AxisHeight + (row++ * RowHeight);
                if (index++ % 2 == 0)
                {
                    Append($"<rect x=\"0\" y=\"{top}\" width=\"{ChartWidth}\" height=\"{RowHeight}\" fill=\"#F8FAFC\"/>");
                }

                rows.Add(task.Id, (top + (RowHeight / 2), task));
            }
        }

        // Weekends, then the hairlines of rows, weeks and months.
        for (var week = 0; week < Days / 7; week++)
        {
            Append($"<rect x=\"{((week * 7) + 5) * DayWidth}\" y=\"{AxisHeight}\" width=\"{2 * DayWidth}\" height=\"{height - AxisHeight}\" fill=\"#CBD5E1\" fill-opacity=\"0.28\"/>");
        }

        for (var line = 0; line < row; line++)
        {
            Append($"<path d=\"M0 {AxisHeight + (line * RowHeight) - 0.25}H{ChartWidth}\" fill=\"none\" stroke=\"#E2E8F0\" stroke-width=\"0.5\"/>");
        }

        for (var week = 1; week < Days / 7; week++)
        {
            Append($"<path d=\"M{week * 7 * DayWidth} 17V{height}\" fill=\"none\" stroke=\"#E2E8F0\" stroke-width=\"0.5\"/>");
        }

        foreach (var month in new[] { new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 1) })
        {
            Append($"<path d=\"M{Day(month)} 3V15\" fill=\"none\" stroke=\"#94A3B8\" stroke-width=\"0.75\"/>");
        }

        Append($"<path d=\"M0.25 0V{height}\" fill=\"none\" stroke=\"#CBD5E1\" stroke-width=\"0.5\"/>");

        // A bracket over the span of each phase.
        foreach (var (middle, left, right) in summaries)
        {
            Append($"<path d=\"M{left} {middle - 3}H{right}V{middle + 4}L{right - 4.5} {middle + 0.5}H{left + 4.5}L{left} {middle + 4}Z\" fill=\"#334155\"/>");
        }

        // Today.
        var today = Day(Today) + (DayWidth / 2);
        Append($"<path d=\"M{today} {AxisHeight}V{height}\" fill=\"none\" stroke=\"#4F46E5\" stroke-width=\"1.1\" stroke-dasharray=\"3 2.5\"/>");
        Append($"<circle cx=\"{today}\" cy=\"{AxisHeight}\" r=\"2.6\" fill=\"#4F46E5\"/>");

        foreach (var (from, to) in Dependencies)
        {
            Connector(rows[from], rows[to]);
        }

        foreach (var (middle, task) in rows.Values.Where(static r => r.Task.IsMilestone))
        {
            var center = Day(task.Due) + (DayWidth / 2);
            var fill = task.Progress >= 1 ? "#F59E0B" : "#FFFFFF";
            Append($"<path d=\"M{center} {middle - Diamond}L{center + Diamond} {middle}L{center} {middle + Diamond}L{center - Diamond} {middle}Z\" fill=\"{fill}\" stroke=\"#F59E0B\" stroke-width=\"1.4\"/>");
        }

        Append($"</svg>");
        return svg.ToString();

        void Append(FormattableString text) => svg.Append(text.ToString(CultureInfo.InvariantCulture));

        // Right, down and right again from the end of one bar to the start of the next; straight down into a milestone.
        void Connector((double Middle, Item Task) from, (double Middle, Item Task) to)
        {
            var (y1, y2) = (from.Middle, to.Middle);
            var x1 = from.Task.IsMilestone ? Day(from.Task.Due) + (DayWidth / 2) + Diamond : Day(from.Task.Due) + DayWidth;
            if (to.Task.IsMilestone)
            {
                var center = Day(to.Task.Due) + (DayWidth / 2);
                var tip = y2 - Diamond - 0.8;
                Append($"<path d=\"M{center} {y1 + (BarHeight / 2)}V{tip - 3}\" fill=\"none\" stroke=\"#64748B\" stroke-width=\"0.8\"/>");
                Append($"<path d=\"M{center} {tip}L{center - 2.4} {tip - 3.8}H{center + 2.4}Z\" fill=\"#64748B\"/>");
                return;
            }

            var x2 = Day(to.Task.From);
            var turn = x1 + 4;
            Append($"<path d=\"M{x1} {y1}H{turn}V{y2}H{x2 - 3}\" fill=\"none\" stroke=\"#64748B\" stroke-width=\"0.8\"/>");
            Append($"<path d=\"M{x2 - 0.3} {y2}L{x2 - 4.1} {y2 - 2.4}V{y2 + 2.4}Z\" fill=\"#64748B\"/>");
        }
    }

    private static Section ScheduleSection()
    {
        var rows = new List<TableRow> { new(["Phase", "Task", "Owner", "Start", "Due", "Progress", "Status"]) };
        foreach (var phase in Phases)
        {
            for (var i = 0; i < phase.Tasks.Length; i++)
            {
                var task = phase.Tasks[i];
                List<TableCell> cells =
                [
                    new TableCell([new Paragraph([new Link(task.Title) { Uri = TaskUri + task.Id, StyleName = "task" }])]),
                    task.Owner,
                    task.IsMilestone ? "—" : Short(task.From),
                    Short(task.Due),
                    new TableCell([ProgressCell(task)]),
                    new TableCell([Chip(task)]),
                ];
                if (i == 0)
                {
                    cells.Insert(0, new TableCell([new Paragraph($"{phase.Number} · {phase.Name}") { StyleName = "bold" }])
                    {
                        RowSpan = phase.Tasks.Length,
                        Background = Zebra,
                    });
                }

                rows.Add(new TableRow([.. cells]));
            }
        }

        return new Section
        {
            Page = Landscape(),
            Footer = Footer(),
            Content =
            [
                new Paragraph("WEBSITE RELAUNCH 2026 · KUNDENWERK AG") { StyleName = "overline", Style = new TextStyle { Color = Indigo } },
                new Spacer(3),
                new Heading(2, "Task schedule"),
                new Spacer(2),
                new Paragraph($"Owners, dates and progress of all tasks and milestones as of {Short(Today)}, 2026.") { StyleName = "muted" },
                new Spacer(12),
                new Table([.. rows])
                {
                    Columns =
                    [
                        TableTrack.Pt(98), TableTrack.Fr(), TableTrack.Pt(86), TableTrack.Pt(46), TableTrack.Pt(46),
                        TableTrack.Pt(108), TableTrack.Pt(78),
                    ],
                    HeaderRows = 1,
                    Summary = "All tasks and milestones of the project by phase, with owner, start, due date, progress and status.",
                    Style = new TableStyle
                    {
                        CellPadding = Edges.Symmetric(6.4, 8),
                        RowBorder = new Border { Width = 0.5, Color = Line },
                        Border = new Border { Width = 0.75, Color = Color.Parse("#CBD5E1") },
                        HeaderBackground = PhaseBackground,
                        HeaderText = new TextStyle { FontSize = 7.5, Weight = FontWeight.Bold, Color = Slate },
                    },
                },
            ],
        };
    }

    private static BlockNode ProgressCell(Item task) => task.IsMilestone
        ? new Paragraph("—") { StyleName = "muted" }
        : new Row(
        [
            new Box([Bar(60, 6, task.Progress, task.Progress >= 1 ? Done : Active, Line)])
            {
                Style = new BoxStyle { Width = 60, Margin = new Edges { Top = 1.8 } },
            },
            new Paragraph(Percent(task.Progress)) { Style = new TextStyle { Align = TextAlign.End } },
        ])
        {
            Gap = 6,
        };

    private static Box Chip(Item task)
    {
        var (label, background, text) = task switch
        {
            { IsMilestone: true, Progress: >= 1 } => ("Reached", "#FEF3C7", "#92400E"),
            { IsMilestone: true } => ("Milestone", "#FEF3C7", "#92400E"),
            { Progress: >= 1 } => ("Done", "#10B981", "#FFFFFF"),
            { Progress: > 0 } => ("In progress", "#DBEAFE", "#1E40AF"),
            _ => ("On track", "#D1FAE5", "#065F46"),
        };
        return new Box(
        [
            new Paragraph(label)
            {
                Style = new TextStyle { FontSize = 7, Weight = FontWeight.Bold, Color = Color.Parse(text), Align = TextAlign.Center },
            },
        ])
        {
            Style = new BoxStyle
            {
                Width = 56,
                Padding = Edges.Symmetric(1.2, 4),
                CornerRadius = 7,
                Background = Color.Parse(background),
            },
        };
    }

    // The distance of the start of a day from the left edge of the chart.
    private static double Day(DateOnly date) => (date.DayNumber - Start.DayNumber) * DayWidth;

    private static string Short(DateOnly date) => date.ToString("MMM d", CultureInfo.InvariantCulture);

    private static string Percent(double share) => string.Create(CultureInfo.InvariantCulture, $"{Math.Round(share * 100)}%");

    private static KeyValuePair<string, ResourceSource> Svg(string name, string svg) =>
        new(name, ResourceSource.Inline(Encoding.UTF8.GetBytes(svg)));

    private static Item Milestone(string id, string title, string owner, DateOnly due, double progress) =>
        new(id, title, owner, due, due, progress) { IsMilestone = true };

    private enum Placement
    {
        Inside,
        Left,
        Right,
    }

    private sealed record Phase(string Number, string Name, Item[] Tasks);

    private sealed record Item(string Id, string Title, string Owner, DateOnly From, DateOnly Due, double Progress)
    {
        public bool IsMilestone { get; init; }

        public Placement Label { get; init; }

        // Calendar days; the first and the due day are both part of the task.
        public int Length => Due.DayNumber - From.DayNumber + 1;
    }
}
