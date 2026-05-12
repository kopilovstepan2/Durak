namespace DurakServer.Models;

public static class CardDeck
{
    private static readonly string[] Suits = { "Hearts", "Diamonds", "Clubs", "Spades" };
    private static readonly string[] Ranks = { "6", "7", "8", "9", "10", "Jack", "Queen", "King", "Ace" };

    public static int GetRankValue(string rank) => Array.IndexOf(Ranks, rank);

    public static List<Card> Create36Deck()
    {
        var deck = new List<Card>();
        foreach (var suit in Suits)
            foreach (var rank in Ranks)
                deck.Add(new Card { Suit = suit, Rank = rank });
        return deck;
    }

    public static void Shuffle(List<Card> deck)
    {
        var rng = new Random();
        for (int i = deck.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }
    }

    public static bool CanBeat(Card attackCard, Card defendCard, Card trumpCard)
    {
        if (attackCard.Suit == trumpCard.Suit)
            return defendCard.Suit == trumpCard.Suit && GetRankValue(defendCard.Rank) > GetRankValue(attackCard.Rank);

        if (defendCard.Suit == trumpCard.Suit)
            return true;

        return defendCard.Suit == attackCard.Suit && GetRankValue(defendCard.Rank) > GetRankValue(attackCard.Rank);
    }
}