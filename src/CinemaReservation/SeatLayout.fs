// Owner: Person 2 - إنشاء المقاعد وحالاتها

module CinemaReservation.SeatLayout

open CinemaReservation.Domain

// 1. Create a new cinema hall with all seats available
let createLayout (hallName: string) (rows: int) (cols: int) : Hall =

    // Check that rows and columns are valid
    if rows <= 0 || cols <= 0 then
        invalidArg "rows" "Rows and columns must be positive"

    // Create all seats
    let seats =
        [
            for row in 0 .. rows - 1 do
                for col in 0 .. cols - 1 do
                    yield
                        {
                            Id = { Row = row; Col = col }
                            Status = Available
                        }
        ]

    // Return the hall
    {
        Name = hallName
        Rows = rows
        Cols = cols
        Seats = seats
    }


// 2. Get a specific seat using its ID
let getSeat (seatId: SeatId) (hall: Hall) : Seat option =

    hall.Seats
    |> List.tryFind (fun seat -> seat.Id = seatId)


// 3. Get all available seats
let getAvailableSeats (hall: Hall) : Seat list =

    hall.Seats
    |> List.filter (fun seat -> seat.Status = Available)


// 4. Get all reserved seats
let getReservedSeats (hall: Hall) : Seat list =

    hall.Seats
    |> List.filter (fun seat -> seat.Status = Reserved)
