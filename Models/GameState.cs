namespace DurakServer.Models;

public enum GamePhase
{
    WaitingForPlayers,
    InProgress,
    Finished
}

public class Player
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<Card> Hand { get; set; } = new();
    public int CardCount => Hand.Count;
}

public class TableCard
{
    public string? AttackerId { get; set; }
    public Card Card { get; set; } = new();
    public Card? BeatenBy { get; set; }
    public bool IsBeaten => BeatenBy != null;
}

public class GameState
{
    public List<Card> Deck { get; set; } = new();
    public Card? TrumpCard { get; set; }
    public List<Card> DiscardPile { get; set; } = new();
    public List<Player> Players { get; set; } = new();
    public string? CurrentAttackerId { get; set; }
    public string? CurrentDefenderId { get; set; }
    public List<string> TurnOrder { get; set; } = new();
    public GamePhase Phase { get; set; } = GamePhase.WaitingForPlayers;
    public List<TableCard> Table { get; set; } = new();
    public string? WinnerId { get; set; }
    public string? LoserId { get; set; }
    public int MaxAttackCards => 6;
    public string? FirstAttackerId { get; set; }
    public int TotalGames { get; set; } = 0;
    public List<string> FinishedPlayers { get; set; } = new();
}