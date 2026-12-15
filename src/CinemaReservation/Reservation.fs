// Owner: Person 5 - تنفيذ الحجز
module Reservation

open Domain

type ReservationResult =
    | Success of updatedLayout: Seat list * reservedSeat: Seat
    | SeatNotFound
    | AlreadyReserved

let seatLabel (row: int) (column: int) : string =
    sprintf "%c%d" (char (int 'A' + row - 1)) column

let findSeat (row: int) (column: int) (layout: Seat list) : Seat option =
    layout |> List.tryFind (fun (s: Seat) -> s.Row = row && s.Column = column)

let private updateSeat (update: Seat -> Seat) (row: int) (column: int) (layout: Seat list) : Seat list =
    layout
    |> List.map (fun (s: Seat) ->
        if s.Row = row && s.Column = column then update s else s)

let reserveSeat (row: int) (column: int) (layout: Seat list) : ReservationResult =
    match findSeat row column layout with
    | None -> SeatNotFound
    | Some seat ->
        match seat.Status with
        | Reserved -> AlreadyReserved
        | Available ->
            let markReserved (s: Seat) = { s with Status = Reserved }
            let newLayout = updateSeat markReserved row column layout
            Success(newLayout, markReserved seat)

let reservationMessage (row: int) (column: int) (result: ReservationResult) : string =
    let label = seatLabel row column
    match result with
    | Success _ -> sprintf "Booking Successful! Seat %s is now Reserved." label
    | AlreadyReserved -> sprintf "Booking Failed: Seat %s is already reserved." label
    | SeatNotFound -> sprintf "Booking Failed: Seat %s does not exist." label

let tryReserve (row: int) (column: int) (layout: Seat list) : Seat list * string =
    let result = reserveSeat row column layout
    let message = reservationMessage row column result
    match result with
    | Success(newLayout, _) -> newLayout, message
    | AlreadyReserved
    | SeatNotFound -> layout, message