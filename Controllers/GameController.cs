using Microsoft.AspNetCore.Mvc;
using DurakServer.Models;

namespace DurakServer.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GameController : ControllerBase
{
    private readonly GameState _game;

    public GameController(GameState game) => _game = game;

    [HttpGet("lobby")]
    public IActionResult Lobby()
    {
        return Ok(new
        {
            players = _game.Players.Select(p => new { p.Id, p.Name }),
            phase = _game.Phase.ToString(),
            totalGames = _game.TotalGames
        });
    }

    [HttpPost("join")]
    public IActionResult Join([FromBody] JoinRequest req)
    {
        if (_game.Phase != GamePhase.WaitingForPlayers)
            return BadRequest("Игра уже началась");
        if (_game.Players.Any(p => p.Name == req.PlayerName))
            return BadRequest("Игрок с таким именем уже есть");
        if (_game.Players.Count >= 6)
            return BadRequest("Максимум 6 игроков");

        _game.Players.Add(new Player { Id = req.PlayerId, Name = req.PlayerName });
        _game.TurnOrder.Add(req.PlayerId);
        return Ok(new { message = $"Игрок {req.PlayerName} присоединился" });
    }

    [HttpPost("start")]
    public IActionResult Start()
    {
        if (_game.Phase != GamePhase.WaitingForPlayers)
            return BadRequest("Игра уже началась");
        if (_game.Players.Count < 2)
            return BadRequest("Минимум 2 игрока");

        _game.FinishedPlayers.Clear();
        _game.Deck = CardDeck.Create36Deck();
        CardDeck.Shuffle(_game.Deck);
        _game.TrumpCard = _game.Deck[^1];

        foreach (var player in _game.Players)
        {
            player.Hand = _game.Deck.Take(6).ToList();
            _game.Deck.RemoveRange(0, 6);
        }

        string? firstAttacker = null;
        int lowestTrumpValue = int.MaxValue;
        foreach (var player in _game.Players)
        {
            var trumpCards = player.Hand.Where(c => c.Suit == _game.TrumpCard!.Suit).ToList();
            if (trumpCards.Any())
            {
                int minValue = trumpCards.Min(c => CardDeck.GetRankValue(c.Rank));
                if (minValue < lowestTrumpValue) { lowestTrumpValue = minValue; firstAttacker = player.Id; }
            }
            else if (lowestTrumpValue == int.MaxValue) { firstAttacker = player.Id; }
        }
        firstAttacker ??= _game.TurnOrder[0];

        _game.FirstAttackerId = firstAttacker;
        _game.CurrentAttackerId = firstAttacker;
        int attackerIdx = _game.TurnOrder.IndexOf(firstAttacker);
        _game.CurrentDefenderId = _game.TurnOrder[(attackerIdx + 1) % _game.TurnOrder.Count];
        _game.TotalGames++;
        _game.Phase = GamePhase.InProgress;
        return Ok(new { message = "Игра началась", trump = _game.TrumpCard });
    }

    [HttpGet("state")]
    public IActionResult GetState([FromQuery] string playerId)
    {
        var player = _game.Players.FirstOrDefault(p => p.Id == playerId);
        if (player == null) return BadRequest("Игрок не в игре");
        return Ok(new
        {
            phase = _game.Phase.ToString(),
            trumpCard = _game.TrumpCard,
            trumpSuit = _game.TrumpCard?.Suit,
            deckCount = _game.Deck.Count,
            myHand = player.Hand,
            myName = player.Name,
            players = _game.Players.Select(p => new { id = p.Id, name = p.Name, cardCount = p.Hand.Count, isAttacker = p.Id == _game.CurrentAttackerId, isDefender = p.Id == _game.CurrentDefenderId, isMe = p.Id == playerId }),
            currentAttackerId = _game.CurrentAttackerId,
            currentDefenderId = _game.CurrentDefenderId,
            table = _game.Table.Select(t => new { attackerId = t.AttackerId, card = t.Card, beatenBy = t.BeatenBy, isBeaten = t.IsBeaten }),
            winnerId = _game.WinnerId,
            loserId = _game.LoserId,
            discardCount = _game.DiscardPile.Count,
            finishedPlayers = _game.FinishedPlayers
        });
    }

    [HttpPost("attack")]
    public IActionResult Attack([FromBody] AttackRequest req)
    {
        if (_game.Phase != GamePhase.InProgress) return BadRequest("Игра не идёт");

        bool isMainAttacker = req.PlayerId == _game.CurrentAttackerId;
        bool canAdd = CanPlayerAddCards(req.PlayerId);
        if (!isMainAttacker && !canAdd) return BadRequest("Сейчас не ваш ход");

        var player = _game.Players.First(p => p.Id == req.PlayerId);
        var card = player.Hand.FirstOrDefault(c => c.Suit == req.Card.Suit && c.Rank == req.Card.Rank);
        if (card == null) return BadRequest("У вас нет такой карты");

        if (_game.Table.Count == 0)
        {
            if (!isMainAttacker) return BadRequest("Первый ход может сделать только атакующий");
            player.Hand.Remove(card);
            _game.Table.Add(new TableCard { AttackerId = req.PlayerId, Card = card });
            CheckAutoWin();
            return Ok(new { message = "Ход сделан" });
        }

        int defenderHandCount = _game.Players.First(p => p.Id == _game.CurrentDefenderId).Hand.Count;
        int unbeaten = _game.Table.Count(t => !t.IsBeaten);
        int maxCards = Math.Min(_game.MaxAttackCards, defenderHandCount + unbeaten);
        if (_game.Table.Count >= maxCards)
            return BadRequest("Нельзя подкинуть больше карт, чем у защищающегося + уже на столе");

        var allowedRanks = _game.Table.SelectMany(t => new[] { t.Card.Rank, t.BeatenBy?.Rank }).Where(r => r != null).Distinct().ToList();
        if (!allowedRanks.Contains(card.Rank))
            return BadRequest("Можно подкидывать только карты того же достоинства");

        player.Hand.Remove(card);
        _game.Table.Add(new TableCard { AttackerId = req.PlayerId, Card = card });
        return Ok(new { message = "Карта подкинута" });
    }

    [HttpPost("defend")]
    public IActionResult Defend([FromBody] DefendRequest req)
    {
        if (_game.Phase != GamePhase.InProgress) return BadRequest("Игра не идёт");
        if (req.PlayerId != _game.CurrentDefenderId) return BadRequest("Сейчас не ваша очередь защищаться");

        var target = _game.Table.FirstOrDefault(t => !t.IsBeaten && t.Card.Suit == req.TargetCard.Suit && t.Card.Rank == req.TargetCard.Rank);
        if (target == null) return BadRequest("Такой атакующей карты нет на столе или она уже отбита");

        var player = _game.Players.First(p => p.Id == req.PlayerId);
        var defendCard = player.Hand.FirstOrDefault(c => c.Suit == req.DefendCard.Suit && c.Rank == req.DefendCard.Rank);
        if (defendCard == null) return BadRequest("У вас нет такой карты для защиты");

        if (!CardDeck.CanBeat(target.Card, defendCard, _game.TrumpCard!))
            return BadRequest("Эта карта не может побить атакующую");

        player.Hand.Remove(defendCard);
        target.BeatenBy = defendCard;
        CheckAutoWin();
        return Ok(new { message = "Карта отбита" });
    }

    [HttpPost("take")]
    public IActionResult Take([FromBody] PlayerActionRequest req)
    {
        if (_game.Phase != GamePhase.InProgress) return BadRequest("Игра не идёт");
        if (req.PlayerId != _game.CurrentDefenderId) return BadRequest("Только защищающийся может взять");

        var defender = _game.Players.First(p => p.Id == req.PlayerId);
        foreach (var t in _game.Table) { defender.Hand.Add(t.Card); if (t.BeatenBy != null) defender.Hand.Add(t.BeatenBy); }
        _game.Table.Clear();
        AdvanceTurn(req.PlayerId);
        DrawCards();
        return Ok(new { message = "Карты взяты" });
    }

    [HttpPost("discard")]
    public IActionResult Discard([FromBody] PlayerActionRequest req)
    {
        if (_game.Phase != GamePhase.InProgress) return BadRequest("Игра не идёт");
        if (req.PlayerId != _game.CurrentDefenderId) return BadRequest("Только защищающийся может завершить");
        if (_game.Table.Any(t => !t.IsBeaten)) return BadRequest("Не все карты отбиты");

        foreach (var t in _game.Table) { _game.DiscardPile.Add(t.Card); if (t.BeatenBy != null) _game.DiscardPile.Add(t.BeatenBy); }
        _game.Table.Clear();
        DrawCards();
        CheckAutoWin();
        if (_game.Phase != GamePhase.Finished) AdvanceTurn(null);
        return Ok(new { message = "Бито" });
    }

    [HttpPost("finishattack")]
    public IActionResult FinishAttack([FromBody] PlayerActionRequest req)
    {
        if (_game.Phase != GamePhase.InProgress) return BadRequest("Игра не идёт");
        if (req.PlayerId != _game.CurrentAttackerId) return BadRequest("Только атакующий может завершить");

        foreach (var t in _game.Table.Where(t => !t.IsBeaten))
        {
            var attacker = _game.Players.FirstOrDefault(p => p.Id == t.AttackerId);
            if (attacker != null) attacker.Hand.Add(t.Card);
        }

        foreach (var t in _game.Table.Where(t => t.IsBeaten))
        {
            _game.DiscardPile.Add(t.Card);
            _game.DiscardPile.Add(t.BeatenBy!);
        }

        _game.Table.Clear();
        DrawCards();
        CheckAutoWin();
        if (_game.Phase != GamePhase.Finished) AdvanceTurn(null);
        return Ok(new { message = "Атака завершена" });
    }

    [HttpPost("reset")]
    public IActionResult Reset()
    {
        _game.Deck.Clear(); _game.DiscardPile.Clear(); _game.Players.Clear(); _game.TurnOrder.Clear(); _game.Table.Clear();
        _game.CurrentAttackerId = null; _game.CurrentDefenderId = null; _game.TrumpCard = null;
        _game.WinnerId = null; _game.LoserId = null; _game.FirstAttackerId = null;
        _game.FinishedPlayers.Clear();
        _game.Phase = GamePhase.WaitingForPlayers;
        return Ok(new { message = "Игра сброшена" });
    }

    private bool CanPlayerAddCards(string pid) => _game.TurnOrder.Contains(pid) && pid != _game.CurrentDefenderId;

    private void DrawCards()
    {
        foreach (var pid in _game.TurnOrder)
        {
            var p = _game.Players.First(pl => pl.Id == pid);
            while (p.Hand.Count < 6 && _game.Deck.Count > 0) { p.Hand.Add(_game.Deck[0]); _game.Deck.RemoveAt(0); }
        }
        _game.TurnOrder.RemoveAll(id => _game.FinishedPlayers.Contains(id));
        if (_game.TurnOrder.Count <= 1 && _game.Deck.Count == 0)
        {
            if (_game.TurnOrder.Count == 1)
                _game.FinishedPlayers.Add(_game.TurnOrder[0]);
            _game.Phase = GamePhase.Finished;
        }
    }

    private void AdvanceTurn(string? skipId)
    {
        _game.TurnOrder.RemoveAll(id => _game.FinishedPlayers.Contains(id));
        if (_game.TurnOrder.Count <= 1) return;

        int idx = _game.TurnOrder.IndexOf(skipId ?? _game.CurrentAttackerId!);
        _game.CurrentAttackerId = _game.TurnOrder[(idx + 1) % _game.TurnOrder.Count];
        _game.CurrentDefenderId = _game.TurnOrder[(_game.TurnOrder.IndexOf(_game.CurrentAttackerId) + 1) % _game.TurnOrder.Count];
    }

    private void CheckAutoWin()
    {
        foreach (var player in _game.Players)
        {
            if (player.Hand.Count == 0 && !_game.FinishedPlayers.Contains(player.Id))
            {
                _game.FinishedPlayers.Add(player.Id);
            }
        }
        if (_game.TurnOrder.All(id => _game.FinishedPlayers.Contains(id)))
            _game.Phase = GamePhase.Finished;
    }
}

public class JoinRequest { public string PlayerId { get; set; } = string.Empty; public string PlayerName { get; set; } = string.Empty; }
public class AttackRequest { public string PlayerId { get; set; } = string.Empty; public Card Card { get; set; } = new(); }
public class DefendRequest { public string PlayerId { get; set; } = string.Empty; public Card TargetCard { get; set; } = new(); public Card DefendCard { get; set; } = new(); }
public class PlayerActionRequest { public string PlayerId { get; set; } = string.Empty; }