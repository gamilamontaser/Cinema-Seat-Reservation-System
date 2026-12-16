// Owner: Person 3 - (Seat Layout GUI)


module CinemaReservation.SeatLayoutForm

open System.Drawing
open System.Windows.Forms
open CinemaReservation.Domain
open CinemaReservation.SeatLayout

/// A seat-layout control plus a function to (re)draw it.
/// Render takes the current hall and the list of seats to highlight as "selected".
type SeatLayoutView =
    { Control: Control
      Render: Hall -> SeatId list -> unit }

// ---------- Layout constants ----------
let private seatSize = 40
let private gap = 6
let private cellStep = seatSize + gap
let private margin = 20
let private labelSize = 28
let private gridLeft = margin + labelSize + gap
let private titleTop = margin
let private screenTop = titleTop + 36
let private headerTop = screenTop + 36
let private seatsTop = headerTop + labelSize + gap
let private minContentWidth = 400

/// Colour used for a seat, chosen by pattern matching on its state.
let seatColor (status: SeatStatus) (isSelected: bool) : Color =
    match status, isSelected with
    | Reserved, _ -> Color.IndianRed
    | Available, true -> Color.SteelBlue
    | Available, false -> Color.MediumSeaGreen

/// Legend entries shown under the grid.
let private legendItems =
    [ Color.MediumSeaGreen, "Available"
      Color.IndianRed, "Reserved"
      Color.SteelBlue, "Selected" ]

/// The seating chart as a 2D array: grid.[row, col] is the (seat id, status) tuple at that
/// position (None if the hall has no seat there). The GUI draws from this grid.
let toSeatGrid (hall: Hall) : ((SeatId * SeatStatus) option)[,] =
    let statusById = Map.ofList hall.Seats
    Array2D.init hall.Rows hall.Cols (fun row col ->
        let seatId = { Row = row; Col = col }
        Map.tryFind seatId statusById |> Option.map (fun status -> seatId, status))

let private gridWidth (hall: Hall) = hall.Cols * cellStep - gap

let private contentWidth (hall: Hall) =
    max minContentWidth (gridLeft + gridWidth hall + margin)

let private contentHeight (hall: Hall) =
    seatsTop + hall.Rows * cellStep + 90

/// Size a standalone form needs to show the whole hall without scrolling.
let preferredClientSize (hall: Hall) : Size =
    Size(contentWidth hall, contentHeight hall)

// ---------- Small control factories ----------
let private makeLabel (text: string) (x: int) (y: int) (w: int) (h: int) (align: ContentAlignment) =
    let label = new Label()
    label.Text <- text
    label.Location <- Point(x, y)
    label.Size <- Size(w, h)
    label.TextAlign <- align
    label

let private makeSeatButton (onSeatClicked: SeatId -> unit) (selected: SeatId list) ((id, status): SeatId * SeatStatus) =
    let isSelected = List.contains id selected
    let button = new Button()
    button.Text <- DomainHelpers.seatLabel id
    button.Size <- Size(seatSize, seatSize)
    button.Location <- Point(gridLeft + id.Col * cellStep, seatsTop + id.Row * cellStep)
    button.FlatStyle <- FlatStyle.Flat
    button.FlatAppearance.BorderSize <- 0
    button.UseVisualStyleBackColor <- false
    button.BackColor <- seatColor status isSelected
    button.ForeColor <- Color.White
    button.Click.Add(fun _ -> onSeatClicked id)
    button

/// Builds every control needed to draw the hall (pure description of the UI).
let private buildControls (onSeatClicked: SeatId -> unit) (hall: Hall) (selected: SeatId list) : Control list =
    let title =
        let l = makeLabel hall.Name margin titleTop (contentWidth hall - 2 * margin) 28 ContentAlignment.MiddleLeft
        l.Font <- new Font(l.Font.FontFamily, 13.0f, FontStyle.Bold)
        l

    let screen =
        let l = makeLabel "SCREEN" gridLeft screenTop (gridWidth hall) 26 ContentAlignment.MiddleCenter
        l.BackColor <- Color.LightGray
        l

    let columnHeaders =
        [ for col in 0 .. hall.Cols - 1 ->
            makeLabel (string (col + 1)) (gridLeft + col * cellStep) headerTop seatSize labelSize ContentAlignment.MiddleCenter ]

    let rowHeaders =
        [ for row in 0 .. hall.Rows - 1 ->
            makeLabel (string (char (int 'A' + row))) margin (seatsTop + row * cellStep) labelSize seatSize ContentAlignment.MiddleCenter ]

    let grid = toSeatGrid hall

    let seatButtons =
        [ for row in 0 .. hall.Rows - 1 do
            for col in 0 .. hall.Cols - 1 do
                match grid.[row, col] with
                | Some cell -> yield makeSeatButton onSeatClicked selected cell
                | None -> () ]

    let legendTop = seatsTop + hall.Rows * cellStep + 10

    let legend =
        legendItems
        |> List.mapi (fun i (color, text) ->
            let x = gridLeft + i * 120
            let swatch = makeLabel "" x (legendTop + 4) 16 16 ContentAlignment.MiddleCenter
            swatch.BackColor <- color
            let caption = makeLabel text (x + 22) legendTop 90 24 ContentAlignment.MiddleLeft
            [ swatch :> Control; caption :> Control ])
        |> List.concat

    let availableCount = getAvailableSeats hall |> List.length
    let reservedCount = getReservedSeats hall |> List.length
    let summary =
        makeLabel
            (sprintf "Available: %d    Reserved: %d    Total: %d" availableCount reservedCount hall.Seats.Length)
            gridLeft (legendTop + 34) (contentWidth hall - gridLeft - margin) 24 ContentAlignment.MiddleLeft

    [ yield title :> Control
      yield screen :> Control
      yield! columnHeaders |> List.map (fun c -> c :> Control)
      yield! rowHeaders |> List.map (fun c -> c :> Control)
      yield! seatButtons |> List.map (fun c -> c :> Control)
      yield! legend
      yield summary :> Control ]

/// Creates the seat-layout control. onSeatClicked is called with the clicked
/// seat's id (for available AND reserved seats) so Person 4/5 decide what to do.
let createSeatLayoutView (onSeatClicked: SeatId -> unit) : SeatLayoutView =
    let container = new Panel()
    container.Dock <- DockStyle.Fill
    container.AutoScroll <- true

    let render (hall: Hall) (selected: SeatId list) =
        container.SuspendLayout()
        let oldControls = container.Controls |> Seq.cast<Control> |> Seq.toList
        container.Controls.Clear()
        oldControls |> List.iter (fun c -> c.Dispose())
        container.Controls.AddRange(buildControls onSeatClicked hall selected |> List.toArray)
        container.ResumeLayout()

    { Control = container
      Render = render }

/// A ready-made window showing the hall (useful for testing this part alone).
let createSeatLayoutForm (hall: Hall) (onSeatClicked: SeatId -> unit) : Form =
    let view = createSeatLayoutView onSeatClicked
    let form = new Form()
    form.Text <- sprintf "Seat Layout - %s" hall.Name
    form.StartPosition <- FormStartPosition.CenterScreen
    let size = preferredClientSize hall
    form.ClientSize <- Size(min size.Width 1200, min size.Height 800)
    form.Controls.Add view.Control
    view.Render hall []
    form
