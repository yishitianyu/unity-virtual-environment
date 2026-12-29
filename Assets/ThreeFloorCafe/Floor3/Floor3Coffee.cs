// Training times are deliberately short. Only the extraction step is timed.
public sealed class Floor3Coffee
{
    public enum Machine { Grinder, Espresso, Water, Frother }
    public static readonly string[] Stations = { "01  Grinder", "02  Espresso", "03  Hot water", "04  Frother" };
    public sealed class Recipe
    {
        public readonly string Name;
        public readonly int Min, Max;
        public readonly Machine Finish;
        public readonly string[] Steps;
        public Recipe(string name, int min, int max, Machine finish, params string[] steps)
        {
            Name = name;
            Min = min;
            Max = max;
            Finish = finish;
            Steps = steps;
        }
    }

    public const string Extraction = "Start extraction";
    public static readonly Recipe[] Menu = {
        new Recipe("Espresso", 4, 6, Machine.Espresso, "Grind beans", "Tamp grounds", Extraction, "Serve espresso"),
        new Recipe("Americano", 6, 8, Machine.Water, "Grind beans", "Tamp grounds", Extraction, "Add hot water", "Serve Americano"),
        new Recipe("Latte", 8, 10, Machine.Frother, "Grind beans", "Tamp grounds", Extraction, "Steam milk", "Pour microfoam", "Serve latte")
    };

    public enum Result { None, Weak, Balanced, Burnt }
    public readonly bool[] Completed = new bool[Menu.Length];
    public int Selection { get; private set; }
    public Recipe Drink => Menu[Selection];
    public Machine Required => Step == 0 ? Machine.Grinder : Step < 3 ? Machine.Espresso : Drink.Finish;
    public bool Active { get; private set; }
    public int Step { get; private set; }
    public bool Running { get; private set; }
    public float Elapsed { get; private set; }
    public Result Rating { get; private set; }
    public bool Finished => Rating != Result.None;
    double started;

    public void StartOrder(int index)
    {
        Active = true;
        Selection = index;
        Step = 0;
        Running = false;
        Elapsed = 0;
        Rating = Result.None;
    }

    public void Cancel() { Active = Running = false; }

    public void Tick(double now)
    {
        if (!Running) return;
        Elapsed = (float)(now - started);
        if (Elapsed <= Drink.Max) return;
        Active = Running = false;
        Rating = Result.Burnt;
    }

    public void Advance(double now)
    {
        Tick(now);
        if (!Active) return;
        if (Running) Running = false;
        else if (Drink.Steps[Step] == Extraction)
        {
            started = now;
            Running = true;
            return;
        }
        if (++Step != Drink.Steps.Length) return;
        Active = false;
        Rating = Elapsed < Drink.Min ? Result.Weak : Result.Balanced;
        if (Rating == Result.Balanced) Completed[Selection] = true;
    }
}
