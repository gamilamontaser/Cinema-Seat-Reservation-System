// Owner: Person 5 - Reservation Management
// Depends on Domain.fs. Must be compiled AFTER Domain.fs (and after SeatLayout.fs / Booking.fs if they are used).
//
// NOTE: the module is called SeatReservation (not Reservation) because Domain.fs
// already has a record type named `Reservation`. Two things with the same name
// can confuse the F# compiler.

module CinemaReservation.SeatReservation

open System
open CinemaReservation.Domain
open CinemaReservation.Domain.DomainHelpers

/// All possible outcomes of trying to reserve one seat.
/// A union forces the caller to handle every case with `match`.
type SeatReservationResult =
    | Success of updatedHall: Hall * reservedSeat: Seat
    | SeatNotFound
    | AlreadyReserved

/// Looks for a seat in the hall. Returns None if it does not exist.
let findSeat (seatId: SeatId) (hall: Hall) : Seat option =
    hall.Seats |> List.tryFind (fun (seat: Seat) -> seat.Id = seatId)

/// Returns a NEW hall where the seat with `seatId` is replaced by `update seat`.
/// `update` is a function passed as a parameter (first-class function).
let private updateSeat (update: Seat -> Seat) (seatId: SeatId) (hall: Hall) : Hall =
    let newSeats =
        hall.Seats
        |> List.map (fun (seat: Seat) ->
            if seat.Id = seatId then update seat else seat)

    { hall with Seats = newSeats }

/// Tries to reserve a seat.
/// - The original hall is never modified (immutable data); a new hall is returned.
/// - A seat that is already Reserved can't be reserved again (prevents double booking).
let reserveSeat (seatId: SeatId) (hall: Hall) : SeatReservationResult =
    match findSeat seatId hall with
    | None -> SeatNotFound
    | Some seat ->
        match seat.Status with
        | Reserved -> AlreadyReserved
        | Available ->
            let markReserved (s: Seat) = { s with Status = Reserved }
            let newHall = updateSeat markReserved seatId hall
            Success(newHall, markReserved seat)

/// seatLabel throws for invalid coordinates, so we guard it before using it in a message.
let private describeSeat (seatId: SeatId) : string =
    if seatId.Row >= 0 && seatId.Row <= 25 && seatId.Col >= 0 then
        seatLabel seatId
    else
        sprintf "(row %d, column %d)" seatId.Row seatId.Col

/// Converts the result into a message for the GUI.
let reservationMessage (seatId: SeatId) (result: SeatReservationResult) : string =
    let label = describeSeat seatId

    match result with
    | Success _ -> sprintf "Booking Successful! Seat %s is now Reserved." label
    | AlreadyReserved -> sprintf "Booking Failed: Seat %s is already reserved." label
    | SeatNotFound -> sprintf "Booking Failed: Seat %s does not exist." label

/// Convenience: reserve + message in one call.
/// Returns the hall to use from now on (unchanged if the booking failed) and the message.
let tryReserve (seatId: SeatId) (hall: Hall) : Hall * string =
    let result = reserveSeat seatId hall
    let message = reservationMessage seatId result

    match result with
    | Success(newHall, _) -> newHall, message
    | AlreadyReserved
    | SeatNotFound -> hall, message

/// Outcome of trying to reserve a seat for a specific showtime in a CinemaSchedule.
type ScheduleReservationResult =
    | ScheduleSuccess of updatedSchedule: CinemaSchedule * updatedHall: Hall * reservedSeat: Seat
    | ShowTimeNotFound
    | ScheduleSeatNotFound
    | ScheduleAlreadyReserved

/// Reserves a seat for a specific showtime, returning an updated immutable CinemaSchedule.
let reserveSeatInSchedule
    (showTime: DateTime)
    (seatId: SeatId)
    (schedule: CinemaSchedule)
    : ScheduleReservationResult =
    match Map.tryFind showTime schedule.HallsByShowTime with
    | None -> ShowTimeNotFound
    | Some hall ->
        match reserveSeat seatId hall with
        | Success(updatedHall, reservedSeat) ->
            let updatedHalls = Map.add showTime updatedHall schedule.HallsByShowTime
            let updatedSchedule = { schedule with HallsByShowTime = updatedHalls }
            ScheduleSuccess(updatedSchedule, updatedHall, reservedSeat)
        | SeatNotFound -> ScheduleSeatNotFound
        | AlreadyReserved -> ScheduleAlreadyReserved

/// Converts a schedule reservation outcome into a readable status message.
let scheduleReservationMessage (seatId: SeatId) (result: ScheduleReservationResult) : string =
    match result with
    | ScheduleSuccess(_, updatedHall, reservedSeat) ->
        reservationMessage seatId (Success(updatedHall, reservedSeat))
    | ScheduleAlreadyReserved ->
        reservationMessage seatId AlreadyReserved
    | ScheduleSeatNotFound ->
        reservationMessage seatId SeatNotFound
    | ShowTimeNotFound ->
        "Booking Failed: Selected show time is not available."