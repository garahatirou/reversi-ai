using System.Diagnostics;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace ReversiV2;

internal static class Program
{
    private static (ulong mine, ulong theirs) ReadBoard(JsonElement board, int player)
    {
        if (board.GetArrayLength() != 8 || player is not (1 or 2))
            throw new InvalidDataException("Expected an 8 by 8 board and player 1 or 2.");
        ulong mine = 0, theirs = 0;
        int index = 0;
        foreach (var row in board.EnumerateArray())
        {
            if (row.GetArrayLength() != 8) throw new InvalidDataException("Expected eight columns.");
            foreach (var square in row.EnumerateArray())
            {
                int disc = square.GetInt32();
                if (disc == player) mine |= 1UL << index;
                else if (disc == 3 - player) theirs |= 1UL << index;
                else if (disc != 0) throw new InvalidDataException("Invalid disc.");
                index++;
            }
        }
        return (mine, theirs);
    }

    private static void Send(string line)
    {
        Console.WriteLine(line);
        Console.Out.Flush();
    }

    private static void Main()
    {
        Console.InputEncoding = new UTF8Encoding(false);
        Console.OutputEncoding = new UTF8Encoding(false);
        var search = new Search();
        // Move JIT startup costs outside the host's first move clock.
        ulong opening = Board.First(Board.Legal(Search.InitialBlack, Search.InitialWhite));
        ulong flips = Board.Flips(Search.InitialBlack, Search.InitialWhite, opening);
        search.Choose(Search.InitialWhite ^ flips, Search.InitialBlack | opening | flips,
            0.09, 120, Stopwatch.GetTimestamp());
        Send("""{"type":"ready"}""");
        while (Console.ReadLine() is { } line)
        {
            long received = Stopwatch.GetTimestamp();
            using var message = JsonDocument.Parse(line);
            var request = message.RootElement;
            if (request.GetProperty("type").GetString() != "move")
                throw new InvalidDataException("Expected a move request.");
            var (mine, theirs) = ReadBoard(request.GetProperty("board"), request.GetProperty("player").GetInt32());
            ulong move = search.Choose(mine, theirs, request.GetProperty("move_time_limit").GetDouble(),
                request.GetProperty("remaining_time").GetDouble(), received);
            if (move == 0) Send("""{"move":null}""");
            else
            {
                int index = BitOperations.TrailingZeroCount(move);
                Send($"{{\"move\":[{index / 8},{index % 8}]}}");
            }
        }
    }
}
