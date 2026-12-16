// Owner: Person 7 - الواجهة الرئيسية والدمج (Integration)

module CinemaReservation.MainForm

open System
open System.Drawing
open System.IO
open System.Windows.Forms
open CinemaReservation.Domain
open CinemaReservation.Domain.DomainHelpers
open CinemaReservation.SeatLayout
open CinemaReservation.Booking
open CinemaReservation.SeatReservation
open CinemaReservation.TicketManagement
open CinemaReservation.SeatLayoutForm

/// Immutable UI/application state managed by MainForm.
type AppState =
    { Schedule: CinemaSchedule
      SelectedShowTime: DateTime
      SelectedSeat: SeatId option
      LoadedTickets: Ticket list
      LastTicket: Ticket option
      LastTicketPath: string option
      StatusMessage: string
      IsError: bool }

/// Returns the Hall layout for the currently selected showtime.
let currentHall (state: AppState) : Hall =
    match tryGetHallForShowTime state.SelectedShowTime state.Schedule with
    | Some hall -> hall
    | None -> createLayout state.Schedule.HallName state.Schedule.Rows state.Schedule.Cols

/// Adapts Person 4's `Booking.validateBookingInSchedule` into the pipeline's validation signature.
let private validateWithBookingModule
    (schedule: CinemaSchedule)
    (request: BookingRequest)
    : Result<BookingRequest, BookingResult * string> =
    match validateBookingInSchedule request schedule with
    | Ok validRequest ->
        Ok { validRequest with CustomerName = validRequest.CustomerName.Trim() }
    | Error err ->
        let mappedResult =
            match err with
            | CustomerNameRequired -> InvalidCustomerName
            | ShowTimeMustBeInFuture
            | ShowTimeNotAvailable -> InvalidShowTime
            | SeatOutsideHall
            | SeatNotFoundInHall -> SeatDoesNotExist

        Error(mappedResult, validationErrorMessage err)

/// First-class function pipeline connecting Booking (P4), Reservation (P5), and TicketManagement (P6).
type BookingPipeline =
    { ValidateRequest: CinemaSchedule -> BookingRequest -> Result<BookingRequest, BookingResult * string>
      ReserveSeat: DateTime -> SeatId -> CinemaSchedule -> ScheduleReservationResult
      CreateAndSaveTicket: Reservation -> Ticket * Result<string, string> }

/// Resolves the `data/` directory (preferring the repository root `data/` folder when present,
/// otherwise falling back to `TicketManagement.defaultFolder`).
let private resolveTicketDirectory () : string =
    let rec findRepoDataDir (dir: DirectoryInfo) =
        if isNull dir then
            None
        else
            let candidate = Path.Combine(dir.FullName, "data")
            let srcCandidate = Path.Combine(dir.FullName, "src")
            if Directory.Exists(candidate) && Directory.Exists(srcCandidate) then
                Some candidate
            else
                findRepoDataDir dir.Parent

    match findRepoDataDir (DirectoryInfo(AppContext.BaseDirectory)) with
    | Some repoData -> repoData
    | None ->
        match findRepoDataDir (DirectoryInfo(Environment.CurrentDirectory)) with
        | Some repoData -> repoData
        | None -> defaultFolder

/// Issues and saves a ticket using Person 6's `TicketManagement` module.
let private issueAndSaveTicket (reservation: Reservation) : Ticket * Result<string, string> =
    let ticket = createTicket reservation
    let saveResult = saveTicket (resolveTicketDirectory ()) ticket
    ticket, saveResult

/// Default integration pipeline connecting real P4 Booking, real P5 Reservation, and real P6 TicketManagement.
let defaultPipeline : BookingPipeline =
    { ValidateRequest = validateWithBookingModule
      ReserveSeat = reserveSeatInSchedule
      CreateAndSaveTicket = issueAndSaveTicket }

let private sameMinute (a: DateTime) (b: DateTime) =
    a.Year = b.Year && a.Month = b.Month && a.Day = b.Day && a.Hour = b.Hour && a.Minute = b.Minute

let private findTicketForSeat (showTime: DateTime) (seatLabelText: string) (tickets: Ticket list) : Ticket option =
    tickets
    |> List.tryFind (fun t ->
        sameMinute t.ShowTime showTime
        && (t.SeatLabels |> List.exists (fun s -> s.Equals(seatLabelText, StringComparison.OrdinalIgnoreCase))))

let private formatTicketsSummary (showTime: DateTime) (tickets: Ticket list) : string =
    let matching = tickets |> List.filter (fun t -> sameMinute t.ShowTime showTime)
    if not (List.isEmpty matching) then
        let lines =
            matching
            |> List.map (fun t ->
                let seats = String.Join(", ", t.SeatLabels)
                sprintf "- %s | %s | %s" seats t.CustomerName t.TicketId)
        sprintf "Saved tickets for this showtime (%d):%s%s" matching.Length Environment.NewLine (String.Join(Environment.NewLine, lines))
    elif not (List.isEmpty tickets) then
        sprintf "No tickets saved for this showtime yet. (Total loaded from data/: %d)" tickets.Length
    else
        "No ticket issued yet."

/// Builds an initial immutable application state from `referenceTime` and loads saved tickets from `ticketFolder`.
let createInitialStateFromFolder (referenceTime: DateTime) (ticketFolder: string) : AppState =
    let showTimes = upcomingShowTimes referenceTime
    let baseSchedule = createSchedule "Cinema Hall 1" 5 8 showTimes
    let loadedTickets = loadTickets ticketFolder
    let restoredSchedule, restoredSeats = applyTicketsToSchedule loadedTickets baseSchedule
    let defaultShowTime =
        match showTimes with
        | first :: _ -> first.Value
        | [] -> DateTime.MinValue

    let initialStatus =
        if List.isEmpty loadedTickets then
            "Select an available seat on the grid or enter Row and Column indices."
        else
            sprintf "Loaded %d ticket(s) from data/ (%d seat(s) restored as Reserved)." loadedTickets.Length restoredSeats

    { Schedule = restoredSchedule
      SelectedShowTime = defaultShowTime
      SelectedSeat = None
      LoadedTickets = loadedTickets
      LastTicket = None
      LastTicketPath = None
      StatusMessage = initialStatus
      IsError = false }

/// Builds an initial immutable application state loading saved tickets from the repository/app `data/` folder.
let createInitialState () : AppState =
    createInitialStateFromFolder DateTime.Now (resolveTicketDirectory ())

/// Switches the active showtime in state and clears any previous seat selection.
let selectShowTime (showTime: DateTime) (state: AppState) : AppState =
    let label =
        state.Schedule.ShowTimes
        |> List.tryFind (fun opt -> opt.Value = showTime)
        |> Option.map (fun opt -> opt.Label)
        |> Option.defaultValue (showTime.ToString("yyyy-MM-dd hh:mm tt"))

    match tryGetHallForShowTime showTime state.Schedule with
    | Some _ ->
        { state with
            SelectedShowTime = showTime
            SelectedSeat = None
            LastTicket = None
            LastTicketPath = None
            StatusMessage = sprintf "Showing seats for %s. Choose an available seat to book." label
            IsError = false }
    | None ->
        { state with
            StatusMessage = sprintf "Show time %s is not scheduled." label
            IsError = true }

/// Converts 1-based UI row/column indices to a 0-based Domain.SeatId.
let toZeroBasedSeatId (oneBasedRow: int) (oneBasedCol: int) : SeatId =
    { Row = oneBasedRow - 1
      Col = oneBasedCol - 1 }

/// Produces a short human-readable summary for the currently targeted seat coordinates.
let describeTargetSeat (hall: Hall) (seatId: SeatId) : string =
    if isSeatInsideHall hall seatId then
        let label = seatLabel seatId
        match getSeat seatId hall with
        | Some seat ->
            match snd seat with
            | Available -> sprintf "Target Seat: %s (Available)" label
            | Reserved -> sprintf "Target Seat: %s (Reserved)" label
        | None -> sprintf "Target Seat: %s (Not Found)" label
    else
        sprintf "Target: Row %d, Col %d (Outside %dx%d hall)" (seatId.Row + 1) (seatId.Col + 1) hall.Rows hall.Cols

/// Updates state when a user selects a seat either from the layout grid or index inputs.
let selectSeat (seatId: SeatId) (state: AppState) : AppState =
    let hall = currentHall state
    if not (isSeatInsideHall hall seatId) then
        { state with
            SelectedSeat = None
            StatusMessage = sprintf "Seat (Row %d, Col %d) does not exist in %s." (seatId.Row + 1) (seatId.Col + 1) hall.Name
            IsError = true }
    else
        let label = seatLabel seatId
        match getSeat seatId hall with
        | Some seat ->
            match snd seat with
            | Reserved ->
                match findTicketForSeat state.SelectedShowTime label state.LoadedTickets with
                | Some existingTicket ->
                    let ticketPath = Path.Combine(resolveTicketDirectory (), existingTicket.TicketId + ".txt")
                    let existingPath = if File.Exists ticketPath then Some ticketPath else None
                    { state with
                        SelectedSeat = Some seatId
                        LastTicket = Some existingTicket
                        LastTicketPath = existingPath
                        StatusMessage =
                            sprintf "Seat %s is reserved by %s (%s). Double-booking is not allowed." label existingTicket.CustomerName existingTicket.TicketId
                        IsError = true }
                | None ->
                    { state with
                        SelectedSeat = Some seatId
                        StatusMessage = sprintf "Seat %s is already reserved for this showtime. Double-booking is not allowed." label
                        IsError = true }
            | Available ->
                { state with
                    SelectedSeat = Some seatId
                    StatusMessage = sprintf "Selected seat %s. Enter customer name and click Book Seat." label
                    IsError = false }
        | None ->
            { state with
                SelectedSeat = None
                StatusMessage = sprintf "Seat %s could not be found." label
                IsError = true }

/// Executes a booking transition functionally using the supplied pipeline and returns the new state + result.
let executeBooking (pipeline: BookingPipeline) (request: BookingRequest) (state: AppState) : AppState * BookingResult =
    match pipeline.ValidateRequest state.Schedule request with
    | Error (errResult, errMessage) ->
        { state with
            StatusMessage = errMessage
            IsError = true },
        errResult
    | Ok validRequest ->
        let resResult = pipeline.ReserveSeat validRequest.ShowTime validRequest.SeatId state.Schedule
        let msg = scheduleReservationMessage validRequest.SeatId resResult

        match resResult with
        | ScheduleSuccess (updatedSchedule, _, reservedSeat) ->
            let reservation =
                { ReservationId = Guid.NewGuid()
                  CustomerName = validRequest.CustomerName
                  Seats = [ fst reservedSeat ]
                  ShowTime = validRequest.ShowTime
                  CreatedAt = DateTime.Now }

            let ticket, saveResult = pipeline.CreateAndSaveTicket reservation

            let nextState =
                match saveResult with
                | Ok filePath ->
                    { state with
                        Schedule = updatedSchedule
                        SelectedShowTime = validRequest.ShowTime
                        SelectedSeat = None
                        LoadedTickets = ticket :: state.LoadedTickets
                        LastTicket = Some ticket
                        LastTicketPath = Some filePath
                        StatusMessage = sprintf "%s Ticket %s saved." msg ticket.TicketId
                        IsError = false }
                | Error saveError ->
                    { state with
                        Schedule = updatedSchedule
                        SelectedShowTime = validRequest.ShowTime
                        SelectedSeat = None
                        LoadedTickets = ticket :: state.LoadedTickets
                        LastTicket = Some ticket
                        LastTicketPath = None
                        StatusMessage = sprintf "%s Ticket %s created, but file save failed: %s" msg ticket.TicketId saveError
                        IsError = true }

            nextState, BookingSucceeded(reservation, ticket)
        | ScheduleAlreadyReserved ->
            { state with StatusMessage = msg; IsError = true }, SeatAlreadyReserved
        | ScheduleSeatNotFound ->
            { state with StatusMessage = msg; IsError = true }, SeatDoesNotExist
        | ShowTimeNotFound ->
            { state with StatusMessage = msg; IsError = true }, InvalidShowTime

/// Helper to create styled labels with consistent vertical rhythm.
let private makeFieldLabel (text: string) (x: int) (y: int) (width: int) =
    let lbl = new Label()
    lbl.Text <- text
    lbl.Location <- Point(x, y)
    lbl.Size <- Size(width, 20)
    lbl.Font <- new Font("Segoe UI", 9.5f, FontStyle.Bold)
    lbl

/// Creates and wires the main application window integrating all CinemaReservation modules.
let createMainForm () : Form =
    let form = new Form()
    form.Text <- "Cinema Seat Reservation System"
    form.StartPosition <- FormStartPosition.CenterScreen
    form.ClientSize <- Size(940, 595)
    form.MinimumSize <- Size(880, 570)
    form.BackColor <- Color.FromArgb(245, 247, 250)
    form.Font <- new Font("Segoe UI", 9.5f)

    let mutable currentState = createInitialState ()
    let mutable isSyncingInputs = false

    // Right sidebar panel for booking inputs, validation status, and ticket preview.
    let sidePanel = new Panel()
    sidePanel.Dock <- DockStyle.Right
    sidePanel.Width <- 390
    sidePanel.BackColor <- Color.White
    sidePanel.Padding <- Padding(18)
    sidePanel.AutoScroll <- true

    let sideDivider = new Panel()
    sideDivider.Dock <- DockStyle.Right
    sideDivider.Width <- 1
    sideDivider.BackColor <- Color.FromArgb(220, 224, 230)

    // Left/center container hosting Person 3's SeatLayoutForm control.
    let layoutHost = new Panel()
    layoutHost.Dock <- DockStyle.Fill
    layoutHost.Padding <- Padding(12)
    layoutHost.BackColor <- Color.FromArgb(245, 247, 250)

    let panelWidth = 350
    let leftX = 18

    let headerLabel = new Label()
    headerLabel.Text <- "Cinema Ticket Booking"
    headerLabel.Location <- Point(leftX, 14)
    headerLabel.Size <- Size(panelWidth, 30)
    headerLabel.Font <- new Font("Segoe UI", 14.0f, FontStyle.Bold)
    headerLabel.ForeColor <- Color.FromArgb(30, 41, 59)

    let nameLabel = makeFieldLabel "Customer Name" leftX 56 panelWidth
    let nameTextBox = new TextBox()
    nameTextBox.Location <- Point(leftX, 78)
    nameTextBox.Size <- Size(panelWidth, 26)
    nameTextBox.PlaceholderText <- "Enter customer full name"

    let showTimeLabel = makeFieldLabel "Show Time" leftX 114 panelWidth
    let showTimeCombo = new ComboBox()
    showTimeCombo.Location <- Point(leftX, 136)
    showTimeCombo.Size <- Size(panelWidth, 26)
    showTimeCombo.DropDownStyle <- ComboBoxStyle.DropDownList
    let showTimes = currentState.Schedule.ShowTimes
    showTimes |> List.iter (fun item -> showTimeCombo.Items.Add(item.Label) |> ignore)
    if showTimeCombo.Items.Count > 0 then
        showTimeCombo.SelectedIndex <- 0

    let indicesLabel = makeFieldLabel "Seat Selection (Row & Column Indices)" leftX 174 panelWidth

    let indicesHint = new Label()
    indicesHint.Text <- "Click a seat on the map or enter 1-based indices (Row 1 = A, Col 1 = 1):"
    indicesHint.Location <- Point(leftX, 195)
    indicesHint.Size <- Size(panelWidth, 32)
    indicesHint.Font <- new Font("Segoe UI", 8.5f)
    indicesHint.ForeColor <- Color.FromArgb(100, 116, 139)

    let rowCaption = new Label()
    rowCaption.Text <- "Row:"
    rowCaption.Location <- Point(leftX, 234)
    rowCaption.Size <- Size(42, 24)
    rowCaption.TextAlign <- ContentAlignment.MiddleLeft

    let rowInput = new NumericUpDown()
    rowInput.Location <- Point(leftX + 46, 232)
    rowInput.Size <- Size(100, 26)
    rowInput.Minimum <- 1M
    rowInput.Maximum <- 26M
    rowInput.Value <- 1M

    let colCaption = new Label()
    colCaption.Text <- "Column:"
    colCaption.Location <- Point(leftX + 168, 234)
    colCaption.Size <- Size(62, 24)
    colCaption.TextAlign <- ContentAlignment.MiddleLeft

    let colInput = new NumericUpDown()
    colInput.Location <- Point(leftX + 234, 232)
    colInput.Size <- Size(116, 26)
    colInput.Minimum <- 1M
    colInput.Maximum <- 50M
    colInput.Value <- 1M

    let targetSeatLabel = new Label()
    targetSeatLabel.Location <- Point(leftX, 266)
    targetSeatLabel.Size <- Size(panelWidth, 22)
    targetSeatLabel.Font <- new Font("Segoe UI", 9.0f, FontStyle.Italic)
    targetSeatLabel.ForeColor <- Color.FromArgb(51, 65, 85)

    let bookButton = new Button()
    bookButton.Text <- "Book Seat"
    bookButton.Location <- Point(leftX, 298)
    bookButton.Size <- Size(224, 38)
    bookButton.BackColor <- Color.FromArgb(37, 99, 235)
    bookButton.ForeColor <- Color.White
    bookButton.FlatStyle <- FlatStyle.Flat
    bookButton.FlatAppearance.BorderSize <- 0
    bookButton.Font <- new Font("Segoe UI", 10.0f, FontStyle.Bold)
    bookButton.Cursor <- Cursors.Hand

    let clearButton = new Button()
    clearButton.Text <- "Clear"
    clearButton.Location <- Point(leftX + 234, 298)
    clearButton.Size <- Size(116, 38)
    clearButton.BackColor <- Color.FromArgb(226, 232, 240)
    clearButton.ForeColor <- Color.FromArgb(30, 41, 59)
    clearButton.FlatStyle <- FlatStyle.Flat
    clearButton.FlatAppearance.BorderSize <- 0
    clearButton.Cursor <- Cursors.Hand

    let statusLabel = new Label()
    statusLabel.Location <- Point(leftX, 348)
    statusLabel.Size <- Size(panelWidth, 52)
    statusLabel.Padding <- Padding(8)
    statusLabel.TextAlign <- ContentAlignment.MiddleLeft
    statusLabel.Font <- new Font("Segoe UI", 9.0f)
    statusLabel.BorderStyle <- BorderStyle.FixedSingle

    let ticketLabel = makeFieldLabel "Issued Ticket Details" leftX 412 panelWidth
    let ticketBox = new TextBox()
    ticketBox.Location <- Point(leftX, 435)
    ticketBox.Size <- Size(panelWidth, 145)
    ticketBox.Multiline <- true
    ticketBox.ReadOnly <- true
    ticketBox.ScrollBars <- ScrollBars.Vertical
    ticketBox.Font <- new Font("Consolas", 8.5f)
    ticketBox.BackColor <- Color.FromArgb(248, 250, 252)
    ticketBox.Text <- "No ticket issued yet."

    let mutable seatViewOpt: SeatLayoutView option = None

    /// Synchronizes all UI controls and the embedded SeatLayoutView with `nextState`.
    let applyState (nextState: AppState) =
        currentState <- nextState

        let selectedList =
            match nextState.SelectedSeat with
            | Some seatId -> [ seatId ]
            | None -> []

        let hall = currentHall nextState
        seatViewOpt |> Option.iter (fun view -> view.Render hall selectedList)

        let targetId = toZeroBasedSeatId (int rowInput.Value) (int colInput.Value)
        targetSeatLabel.Text <- describeTargetSeat hall targetId

        statusLabel.Text <- nextState.StatusMessage
        if nextState.IsError then
            statusLabel.BackColor <- Color.FromArgb(254, 226, 226)
            statusLabel.ForeColor <- Color.FromArgb(153, 27, 27)
        else
            statusLabel.BackColor <- Color.FromArgb(236, 253, 245)
            statusLabel.ForeColor <- Color.FromArgb(6, 95, 70)

        match nextState.LastTicket, nextState.LastTicketPath with
        | Some ticket, Some filePath ->
            ticketBox.Text <-
                sprintf "%s%sSaved to: %s" (formatTicket ticket) Environment.NewLine filePath
        | Some ticket, None ->
            ticketBox.Text <- formatTicket ticket
        | None, _ ->
            ticketBox.Text <- formatTicketsSummary nextState.SelectedShowTime nextState.LoadedTickets

    /// Callback passed as a first-class function to SeatLayoutForm.createSeatLayoutView.
    let onSeatClicked (seatId: SeatId) =
        isSyncingInputs <- true
        rowInput.Value <- decimal (seatId.Row + 1)
        colInput.Value <- decimal (seatId.Col + 1)
        isSyncingInputs <- false

        currentState |> selectSeat seatId |> applyState

    let seatView = createSeatLayoutView onSeatClicked
    seatView.Control.Font <- new Font("Segoe UI", 9.0f)
    seatViewOpt <- Some seatView
    layoutHost.Controls.Add(seatView.Control)

    let onIndexChanged _ =
        if not isSyncingInputs then
            let seatId = toZeroBasedSeatId (int rowInput.Value) (int colInput.Value)
            currentState |> selectSeat seatId |> applyState

    rowInput.ValueChanged.Add(onIndexChanged)
    colInput.ValueChanged.Add(onIndexChanged)

    showTimeCombo.SelectedIndexChanged.Add(fun _ ->
        if showTimeCombo.SelectedIndex >= 0 && showTimeCombo.SelectedIndex < showTimes.Length then
            let selectedTime = showTimes.[showTimeCombo.SelectedIndex].Value
            currentState |> selectShowTime selectedTime |> applyState
    )

    bookButton.Click.Add(fun _ ->
        let selectedShowTime =
            if showTimeCombo.SelectedIndex >= 0 && showTimeCombo.SelectedIndex < showTimes.Length then
                showTimes.[showTimeCombo.SelectedIndex].Value
            else
                DateTime.MinValue

        let targetSeatId =
            match currentState.SelectedSeat with
            | Some seatId -> seatId
            | None -> toZeroBasedSeatId (int rowInput.Value) (int colInput.Value)

        let request =
            { CustomerName = nameTextBox.Text
              SeatId = targetSeatId
              ShowTime = selectedShowTime }

        let nextState, result = executeBooking defaultPipeline request currentState
        applyState nextState

        match result with
        | BookingSucceeded _ ->
            nameTextBox.Clear()
            nameTextBox.Focus() |> ignore
        | _ -> ()
    )

    clearButton.Click.Add(fun _ ->
        nameTextBox.Clear()
        isSyncingInputs <- true
        rowInput.Value <- 1M
        colInput.Value <- 1M
        isSyncingInputs <- false

        { currentState with
            SelectedSeat = None
            StatusMessage = "Selection cleared. Choose a seat to book."
            IsError = false }
        |> applyState
    )

    sidePanel.Controls.AddRange(
        [| headerLabel :> Control
           nameLabel :> Control
           nameTextBox :> Control
           showTimeLabel :> Control
           showTimeCombo :> Control
           indicesLabel :> Control
           indicesHint :> Control
           rowCaption :> Control
           rowInput :> Control
           colCaption :> Control
           colInput :> Control
           targetSeatLabel :> Control
           bookButton :> Control
           clearButton :> Control
           statusLabel :> Control
           ticketLabel :> Control
           ticketBox :> Control |]
    )

    form.Controls.Add(layoutHost)
    form.Controls.Add(sideDivider)
    form.Controls.Add(sidePanel)

    applyState currentState
    form
