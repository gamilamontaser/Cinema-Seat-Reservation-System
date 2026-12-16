// Owner: Person 7

module CinemaReservation.Program

open System
open System.Windows.Forms
open CinemaReservation.MainForm

[<STAThread>]
[<EntryPoint>]
let main _argv =
    Application.EnableVisualStyles()
    Application.SetCompatibleTextRenderingDefault(false)
    Application.SetHighDpiMode(HighDpiMode.DpiUnaware) |> ignore
    use mainForm = createMainForm ()
    Application.Run(mainForm)
    0
