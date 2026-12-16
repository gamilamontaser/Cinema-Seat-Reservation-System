// Owner: Person 6 - إنشاء التذاكر وحفظها

// الاسم TicketManagement (مش Ticket) عشان فيه type اسمه Ticket في Domain.fs
module CinemaReservation.TicketManagement

open System
open System.Globalization
open System.IO
open CinemaReservation.Domain

/// Generates a unique ticket id, e.g. TKT-3F2A...
let generateTicketId () : string =
    "TKT-" + Guid.NewGuid().ToString("N").ToUpper()

/// Builds a ticket from a confirmed reservation.
let createTicket (reservation: Reservation) : Ticket =
    { TicketId = generateTicketId ()
      ReservationId = reservation.ReservationId
      CustomerName = reservation.CustomerName
      SeatLabels = reservation.Seats |> List.map DomainHelpers.seatLabel
      ShowTime = reservation.ShowTime
      IssuedAt = DateTime.Now }

/// Converts a ticket to the text written in the file.
let formatTicket (ticket: Ticket) : string =
    [ sprintf "Ticket ID:      %s" ticket.TicketId
      sprintf "Reservation ID: %O" ticket.ReservationId
      sprintf "Customer:       %s" ticket.CustomerName
      sprintf "Seats:          %s" (String.concat ", " ticket.SeatLabels)
      sprintf "Show time:      %s" (ticket.ShowTime.ToString("yyyy-MM-dd HH:mm"))
      sprintf "Issued at:      %s" (ticket.IssuedAt.ToString("yyyy-MM-dd HH:mm")) ]
    |> String.concat Environment.NewLine

/// The "data" folder next to the exe.
let defaultFolder = Path.Combine(AppContext.BaseDirectory, "data")

/// Saves the ticket to <folder>/<TicketId>.txt
/// Returns Ok path, or Error message if writing fails.
let saveTicket (folder: string) (ticket: Ticket) : Result<string, string> =
    try
        Directory.CreateDirectory(folder) |> ignore
        let path = Path.Combine(folder, ticket.TicketId + ".txt")
        File.WriteAllText(path, formatTicket ticket)
        Ok path
    with
    | :? IOException as ex -> Error ex.Message
    | :? UnauthorizedAccessException as ex -> Error ex.Message

let private tryParseTicketDate (value: string) : DateTime option =
    let formats =
        [| "yyyy-MM-dd HH:mm"
           "yyyy-MM-dd HH:mm:ss"
           "yyyy-MM-dd hh:mm tt" |]

    match DateTime.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.None) with
    | true, dt -> Some dt
    | false, _ ->
        match DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None) with
        | true, dt -> Some dt
        | false, _ -> None

/// Parses a formatted ticket text back into a Ticket record.
let tryParseTicket (content: string) : Ticket option =
    if String.IsNullOrWhiteSpace content then
        None
    else
        let fields =
            content.Split([| '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries)
            |> Array.choose (fun line ->
                let colonIndex = line.IndexOf(':')
                if colonIndex > 0 then
                    let key = line.Substring(0, colonIndex).Trim().ToLowerInvariant()
                    let value = line.Substring(colonIndex + 1).Trim()
                    Some(key, value)
                else
                    None)
            |> Map.ofArray

        let tryGet keys =
            keys |> List.tryPick (fun k -> Map.tryFind k fields)

        match
            tryGet [ "ticket id" ],
            tryGet [ "reservation id"; "reservation" ],
            tryGet [ "customer" ],
            tryGet [ "seats"; "seat(s)" ],
            tryGet [ "show time" ],
            tryGet [ "issued at" ]
        with
        | Some ticketId, Some resIdText, Some customer, Some seatsText, Some showTimeText, Some issuedAtText ->
            match Guid.TryParse(resIdText), tryParseTicketDate showTimeText, tryParseTicketDate issuedAtText with
            | (true, reservationId), Some showTime, Some issuedAt ->
                let seatLabels =
                    seatsText.Split([| ',' |], StringSplitOptions.RemoveEmptyEntries)
                    |> Array.map (fun s -> s.Trim())
                    |> Array.filter (fun s -> not (String.IsNullOrWhiteSpace s))
                    |> Array.toList

                if String.IsNullOrWhiteSpace ticketId || String.IsNullOrWhiteSpace customer || List.isEmpty seatLabels then
                    None
                else
                    Some
                        { TicketId = ticketId
                          ReservationId = reservationId
                          CustomerName = customer
                          SeatLabels = seatLabels
                          ShowTime = showTime
                          IssuedAt = issuedAt }
            | _ -> None
        | _ -> None

/// Loads all valid ticket files (`*.txt`) from the given folder, newest first.
let loadTickets (folder: string) : Ticket list =
    if not (Directory.Exists folder) then
        []
    else
        Directory.GetFiles(folder, "*.txt")
        |> Array.toList
        |> List.choose (fun path ->
            try
                File.ReadAllText(path) |> tryParseTicket
            with
            | :? IOException
            | :? UnauthorizedAccessException -> None)
        |> List.sortByDescending (fun ticket -> ticket.IssuedAt)
