// Owner: Person 4 - التحقق من اختيار المقعد


// Owner: Person 4 - Booking System & Validation

module CinemaReservation.Booking

open System
open CinemaReservation.Domain
open CinemaReservation.Domain.DomainHelpers

/// Possible validation errors before reservation.
type BookingValidationError =
    | CustomerNameRequired
    | ShowTimeMustBeInFuture
    | ShowTimeNotAvailable
    | SeatOutsideHall
    | SeatNotFoundInHall

/// Validates the customer name.
let validateCustomerName (name: string) : bool =
    isValidCustomerName name

/// Validates that the show time is in the future.
let validateShowTime (showTime: DateTime) : bool =
    showTime > DateTime.Now

/// Validates that the selected seat belongs to the hall.
let validateSeat (seatId: SeatId) (hall: Hall) : bool =
    isSeatInsideHall hall seatId

/// Validates the complete booking request.
/// Returns Ok request if all checks pass.
let validateBookingRequest
    (request: BookingRequest)
    (hall: Hall)
    : Result<BookingRequest, BookingValidationError> =

    if not (validateCustomerName request.CustomerName) then
        Error CustomerNameRequired

    elif not (validateShowTime request.ShowTime) then
        Error ShowTimeMustBeInFuture

    elif not (validateSeat request.SeatId hall) then
        Error SeatOutsideHall

    else
        match SeatLayout.getSeat request.SeatId hall with
        | None -> Error SeatNotFoundInHall
        | Some _ -> Ok request

/// Converts validation errors into readable messages.
let validationErrorMessage (error: BookingValidationError) : string =

    match error with
    | CustomerNameRequired ->
        "Please enter a valid customer name."

    | ShowTimeMustBeInFuture ->
        "Please select a future show time."

    | SeatOutsideHall ->
        "The selected seat is outside the hall."

    | SeatNotFoundInHall ->
        "The selected seat does not exist."

    | ShowTimeNotAvailable ->
        "Please select a scheduled show time."

/// Validates a booking request against the hall corresponding to its showtime in the schedule.
let validateBookingInSchedule
    (request: BookingRequest)
    (schedule: CinemaSchedule)
    : Result<BookingRequest, BookingValidationError> =

    if not (validateCustomerName request.CustomerName) then
        Error CustomerNameRequired
    elif not (validateShowTime request.ShowTime) then
        Error ShowTimeMustBeInFuture
    else
        match SeatLayout.tryGetHallForShowTime request.ShowTime schedule with
        | None -> Error ShowTimeNotAvailable
        | Some hall -> validateBookingRequest request hall
