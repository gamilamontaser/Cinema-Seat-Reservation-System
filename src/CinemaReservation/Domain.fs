// Owner: Person 1 - Project Setup & Shared Data Models
// This file is compiled first. Other modules should use these shared types.

module CinemaReservation.Domain

open System

/// The state of a seat in the cinema hall.
type SeatStatus =
    | Available
    | Reserved

/// A seat coordinate. Row and Col are zero-based:
/// Row 0 = A, Row 1 = B; Col 0 = seat 1, Col 1 = seat 2.
type SeatId =
    { Row: int
      Col: int }


type Seat = SeatId * SeatStatus

/// The complete seating layout for one cinema hall.
type Hall =
    { Name: string
      Rows: int
      Cols: int
      Seats: Seat list }

/// A scheduled screening time paired with its display label.
type ShowTimeOption =
    { Label: string
      Value: DateTime }

/// Immutable schedule mapping each showtime to its independent hall layout.
type CinemaSchedule =
    { HallName: string
      Rows: int
      Cols: int
      ShowTimes: ShowTimeOption list
      HallsByShowTime: Map<DateTime, Hall> }

/// Data entered by the user before a reservation is confirmed.
type BookingRequest =
    { CustomerName: string
      SeatId: SeatId
      ShowTime: DateTime }

/// A confirmed reservation. The list permits a reservation to contain
/// one or more seats, even if the first version of the GUI books one seat.
type Reservation =
    { ReservationId: Guid
      CustomerName: string
      Seats: SeatId list
      ShowTime: DateTime
      CreatedAt: DateTime }

/// Ticket issued for a confirmed reservation.
type Ticket =
    { TicketId: string
      ReservationId: Guid
      CustomerName: string
      SeatLabels: string list
      ShowTime: DateTime
      IssuedAt: DateTime }

/// Result returned by the booking/validation workflow.
type BookingResult =
    | BookingSucceeded of Reservation * Ticket
    | SeatAlreadyReserved
    | SeatDoesNotExist
    | InvalidCustomerName
    | InvalidShowTime

/// Shared helper functions for displaying and validating identifiers.
module DomainHelpers =

    /// Converts a zero-based seat coordinate to a human-readable label (e.g. B3).
    let seatLabel (seatId: SeatId) =
        if seatId.Row < 0 || seatId.Row > 25 || seatId.Col < 0 then
            invalidArg "seatId" "Seat coordinates must be non-negative and row must be between 0 and 25."
        let rowLetter = char (int 'A' + seatId.Row)
        sprintf "%c%d" rowLetter (seatId.Col + 1)

    /// Parses a human-readable seat label (e.g. B3) back into a zero-based SeatId.
    let tryParseSeatLabel (label: string) : SeatId option =
        if String.IsNullOrWhiteSpace label then
            None
        else
            let trimmed = label.Trim().ToUpperInvariant()
            if trimmed.Length < 2 then
                None
            else
                let rowChar = trimmed.[0]
                if rowChar < 'A' || rowChar > 'Z' then
                    None
                else
                    match Int32.TryParse(trimmed.Substring(1)) with
                    | true, colNumber when colNumber >= 1 ->
                        Some
                            { Row = int rowChar - int 'A'
                              Col = colNumber - 1 }
                    | _ -> None

    /// Checks whether a seat coordinate is inside the supplied hall dimensions.
    let isSeatInsideHall (hall: Hall) (seatId: SeatId) =
        seatId.Row >= 0
        && seatId.Row < hall.Rows
        && seatId.Col >= 0
        && seatId.Col < hall.Cols

    /// Checks whether the customer name contains non-whitespace characters.
    let isValidCustomerName (name: string) =
        not (String.IsNullOrWhiteSpace name)
