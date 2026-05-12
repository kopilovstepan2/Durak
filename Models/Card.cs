namespace DurakServer.Models;

public class Card
{
    public string Suit { get; set; } = string.Empty;
    public string Rank { get; set; } = string.Empty;
    public string Color => (Suit == "Hearts" || Suit == "Diamonds") ? "red" : "black";
    public string Symbol => Suit switch
    {
        "Hearts" => "♥",
        "Diamonds" => "♦",
        "Clubs" => "♣",
        "Spades" => "♠",
        _ => "?"
    };
}