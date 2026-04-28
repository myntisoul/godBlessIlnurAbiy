namespace godBlessIlnurAbiy;
class Program
{
    private static readonly object _consoleLock = new object();
    private static Random random = new Random();
    private static int tick = 0;
    private static CancellationTokenSource cts;
    private static CancellationTokenSource ctsCast;
    private static Task clock;
    private static Task eventManager;
    private static Task cast;
    private static bool isCasting;
    private static Dictionary<string, int> history = new Dictionary<string, int>();
    

    private static string pathLog = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "battleLog.txt");
    private static string pathSave = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GameSaveFile.txt");

    private static int playerHP;
    private static int enemyHP;

    private static string currentInput = "";

    static void RedrawInput()
    {
        Console.Write("\r");
        Console.Write("> " + currentInput + " ");
        Console.SetCursorPosition(2 + currentInput.Length, Console.CursorTop);
    }

    static void PrintEventSafe(string message)
    {
        lock (_consoleLock)
        {
            Console.Write("\r" + new string(' ', Console.WindowWidth) + "\r");
            Console.WriteLine(message);
            Console.Write("> " + currentInput);
        }
    }

    static string ReadInput()
    {
        currentInput = "";

        Console.Write("> ");

        while (true)
        {
            var key = Console.ReadKey(true);

            lock (_consoleLock)
            {
                if (key.Key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    string result = currentInput;
                    currentInput = "";
                    return result;
                }
                else if (key.Key == ConsoleKey.Backspace && currentInput.Length > 0)
                {
                    currentInput = currentInput[..^1];
                    RedrawInput();
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    currentInput += key.KeyChar;
                    Console.Write(key.KeyChar);
                }
            }
        }
    }

    public static int PositiveIntInput(string message)
    {
        Console.WriteLine(message);
        string n;
        do
        {
            n = Console.ReadLine();
            if (int.TryParse(n, out int N) && N > 0)
            {
                return N;
            }
            else Console.WriteLine("чё сказал");
        } while (true);
    }

    public static void ShowHistory()
    {
        foreach (string key in history.Keys)
        {
            Console.Write($"{key}={history[key]} ");
        }
        Console.WriteLine();
    }

    public static async Task RunGameClockAsync(CancellationToken cancelToken)
    { 
        while (!cancelToken.IsCancellationRequested)
        {
            await Task.Delay(1000);
            tick++; 
        }
    }

    private static bool isEvent = false;

    public static async Task EventManager(CancellationToken cancelToken)
    {
        do
        {
            int triggerTick = random.Next(2, 6);
            await Task.Delay(triggerTick * 1000);
            await TriggerEvent();
        }
        while (!cancelToken.IsCancellationRequested);
    }

    public static async Task TriggerEvent()
    {
        CancellationTokenSource cts = new CancellationTokenSource();
        int eventIndex = random.Next(0, 3);
        switch (eventIndex)
        {
            case 0:
                PrintEventSafe("папочка зол");
                isCasting = false;
                int damage = random.Next(2, 7);
                playerHP -= damage;
                PrintEventSafe($"противник прописал вам люлей и нанёс {damage} урона");
                File.AppendAllText(pathLog, $"{DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")} | EVENT | kind=RAGE | hpDelta={-damage} | playerHP={playerHP}" + Environment.NewLine);
                ctsCast.Cancel();
                history["EVENT"]++;
                break;
            case 1:
                PrintEventSafe("вы нашли бинт");
                int heal = random.Next(1, 5);
                if (playerHP + heal > 100)
                {
                    heal = 100 - playerHP;
                    playerHP = 100;
                }
                else playerHP += heal;
                PrintEventSafe($"вы восстановили {heal} здоровья");
                history["EVENT"]++;
                File.AppendAllText(pathLog, $"{DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")} | EVENT | kind=BANDAGE | hpDelta={heal} | playerHP={playerHP}" + Environment.NewLine);
                break;
            case 2:
                history["EVENT"]++;
                PrintEventSafe("тишина. ничего не произошло");
                File.AppendAllText(pathLog, $"{DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")} | EVENT | kind=CALM | hpDelta=0 | playerHP={playerHP}" + Environment.NewLine);
                break;
        }
        
    }

    public static async Task Cast(CancellationToken cancelToken)
    {
        if (!isCasting)
        {
            isCasting = true;
            PrintEventSafe("кастуем заклинание");
            while (!cancelToken.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(3000, cancelToken);
                    int damage = 25;
                    enemyHP -= damage;
                    PrintEventSafe($"вы скастовали заклинание, враг получил {damage} урона");
                    File.AppendAllText(pathLog, $"{DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")} CAST_SUCCESFUL" + Environment.NewLine);
                    isCasting = false;
                    history["CAST_SUCCESS"]++;
                    break;
                }
                catch (TaskCanceledException)
                {
                    PrintEventSafe("враг сбил вам каст");
                    history["CAST_CANCEL"]++;
                    File.AppendAllText(pathLog, $"{DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")} CAST_CANCELED | reason=RAGE" + Environment.NewLine);
                    isCasting = false;
                    break;
                }
            }
            
        }
        else { Console.WriteLine("вы уже кастуете заклинание"); }
    }

    static void Main()
    {
        if (File.Exists(pathLog) && File.Exists(pathSave))
        {
            int menu = PositiveIntInput("1 — Начать заново\r\n2 — Продолжить\r\n");
            switch (menu)
            {
                case 1:
                    File.WriteAllText(pathLog, "");
                    playerHP = 100; enemyHP = 300;
                    history = new Dictionary<string, int>
                    {
                        { "ATTACK", 0 }, { "HEAL", 0}, { "EVENT", 0}, { "CAST_CANCELLED", 0}, { "CAST_SUCCESS", 0}
                    };
                    Game();
                    break;
                case 2:
                    string[] saveLines = File.ReadAllLines(pathSave);
                    string[] save1 = saveLines[0].Split(" ");
                    playerHP = int.Parse(save1[1]); enemyHP = int.Parse(save1[3]);
                    string[] save2 = saveLines[1].Split(" ");
                    for (int i = 0; i < save2.Length - 1; i += 2)
                    {
                        history[save2[i]] = int.Parse(save2[i + 1]);
                    }
                    ShowHistory();
                    Game();
                    break;
            }
        }
        else
        {
            if (!File.Exists(pathLog))
            {
                using (File.Create(pathLog)) { }
            }
            if (!File.Exists(pathSave))
            {
                using (File.Create(pathSave)) { }
            }
            playerHP = 100; enemyHP = 300;
            Game();
        }
    }

    static void Game()
    {
        isCasting = false;
        cts = new CancellationTokenSource();
        ctsCast = new CancellationTokenSource();
        clock = RunGameClockAsync(cts.Token);
        eventManager = EventManager(cts.Token);

        do
        {
            Console.WriteLine($"playerHP: {playerHP}, enemyHP: {enemyHP}, tick: {tick}");
            Console.WriteLine("введите: attack/heal/cast/stats/log/exit");
            string action = ReadInput();
            switch (action)
            {
                case "attack":
                    int dmg = random.Next(8, 16);
                    enemyHP -= dmg;
                    history["ATTACK"]++;
                    File.AppendAllText(pathLog, $"{DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")} | ATTACK | dmg={dmg} | enemyHP={enemyHP} | playerHP={playerHP}" + Environment.NewLine);
                    break;
                case "heal":
                    int heal = random.Next(5, 13);
                    if (playerHP + heal <= 100)
                        playerHP += heal;
                    else { heal = 100 - playerHP; playerHP = 100; }
                    history["HEAL"]++;
                    File.AppendAllText(pathLog, $"{DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")} | HEAL | value={heal} | playerHP={playerHP}" + Environment.NewLine);
                    break;
                case "stats":
                    Console.WriteLine($"playerHP: {playerHP}, enemyHP: {enemyHP}, tick: {tick}");
                    break;
                case "exit":
                    File.WriteAllText(pathSave, $"playerHP: {playerHP} enemyHP: {enemyHP} tick: {tick}" + Environment.NewLine);
                    cts.Cancel();
                    foreach (string key in history.Keys)
                    {
                        File.AppendAllText(pathSave, $"{key} {history[key]} ");
                    }
                    Environment.Exit(0);
                    break;
                case "log":
                    string[] stringLog = File.ReadAllLines(pathLog);
                    int n;
                    if (stringLog.Length >= 10) n = 10;
                    else n = stringLog.Length;
                    for (int i = 0; i < n; i++) Console.WriteLine(stringLog[i]);
                    break;
                case "cast":
                    ctsCast = new CancellationTokenSource();
                    cast = Cast(ctsCast.Token);
                    break;
            } 
        } while (playerHP > 0 && enemyHP > 0);
        if (playerHP <= 0) Console.WriteLine("вы сдохли((9(");
        else if (enemyHP <= 0) Console.WriteLine("противник сдох. победаааа");
        File.Delete(pathLog); File.Delete(pathSave);
        ShowHistory(); 
    }
}