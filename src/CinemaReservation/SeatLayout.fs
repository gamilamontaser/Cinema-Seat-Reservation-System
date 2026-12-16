// Owner: Person 2 - إنشاء المقاعد وحالاتها

module CinemaReservation.SeatLayout

open System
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


// 5. Build up to 5 upcoming showtime options after the supplied reference time
let upcomingShowTimes (referenceTime: DateTime) : ShowTimeOption list =
    let today = referenceTime.Date
    let tomorrow = today.AddDays(1.0)
    let candidates =
        [ { Label = "Today - 02:00 PM"; Value = today.AddHours(14.0) }
          { Label = "Today - 05:00 PM"; Value = today.AddHours(17.0) }
          { Label = "Today - 08:00 PM"; Value = today.AddHours(20.0) }
          { Label = "Today - 11:00 PM"; Value = today.AddHours(23.0) }
          { Label = "Tomorrow - 02:00 PM"; Value = tomorrow.AddHours(14.0) }
          { Label = "Tomorrow - 05:00 PM"; Value = tomorrow.AddHours(17.0) }
          { Label = "Tomorrow - 08:00 PM"; Value = tomorrow.AddHours(20.0) }
          { Label = "Tomorrow - 11:00 PM"; Value = tomorrow.AddHours(23.0) }
          { Label = "Next Day - 07:00 PM"; Value = tomorrow.AddDays(1.0).AddHours(19.0) } ]

    candidates
    |> List.filter (fun option -> option.Value > referenceTime)
    |> List.truncate 5


// 6. Create an independent hall layout for each showtime in the schedule
let createSchedule (hallName: string) (rows: int) (cols: int) (showTimes: ShowTimeOption list) : CinemaSchedule =
    let hallsByShowTime =
        showTimes
        |> List.map (fun showTime ->
            let hall = createLayout (sprintf "%s (%s)" hallName showTime.Label) rows cols
            showTime.Value, hall)
        |> Map.ofList

    { HallName = hallName
      Rows = rows
      Cols = cols
      ShowTimes = showTimes
      HallsByShowTime = hallsByShowTime }


// 7. Retrieve the hall layout for a given showtime, if scheduled
let tryGetHallForShowTime (showTime: DateTime) (schedule: CinemaSchedule) : Hall option =
    Map.tryFind showTime schedule.HallsByShowTime
