// Owner: Person 6 - إنشاء التذاكر وحفظها

// الاسم TicketManagement (مش Ticket) عشان فيه type اسمه Ticket في Domain.fs
module CinemaReservation.TicketManagement

open System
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
