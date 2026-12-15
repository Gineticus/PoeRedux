using PoeRedux.Models;
using PoeRedux.Services;
using System.Runtime.CompilerServices;

namespace PoeRedux.Data;

/// <param name="Row">Row of MinimapIcons.datc64, which is also the cell of the icon sheet.</param>
/// <param name="Name">The icon's Id, the name a patch stores.</param>
/// <param name="Rgba">64 by 64 pixels, RGBA, or null when the sheet has no such cell or could not be read.</param>
public sealed record MinimapIconPicture(int Row, string Name, byte[]? Rgba);

/// <summary>Every minimap icon of a game with its picture, read from the game's own files.</summary>
public static class MinimapIconPictures
{
    /// <summary>The MinimapIcons table of <paramref name="game"/>.</summary>
    public static string TablePath(PoeGame game) =>
        (game == PoeGame.PoE2 ? "data/balance/" : "data/") + "minimapicons.datc64";

    /// <summary>
    /// Reads the icons from the game file at <paramref name="indexPath"/> (Content.ggpk or _.index.bin) without
    /// changing it. Pictures are left out, and a reason is returned, when the sheet cannot be read.
    /// </summary>
    /// <exception cref="InvalidDataException">The game has no MinimapIcons table, or it cannot be read.</exception>
    public static (List<MinimapIconPicture> Icons, string? SheetProblem) Read(string indexPath, PoeGame game)
    {
        try
        {
            return ReadCore(indexPath, game);
        }
        finally
        {
            // ReadFiles opens a separate, read-only index. Drop it and the decoded sheet together.
            GameIndex.ReleaseMemory();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (List<MinimapIconPicture>, string?) ReadCore(string indexPath, PoeGame game)
    {
        var table = TablePath(game);
        var files = GameIndex.ReadFiles(indexPath, [table, MinimapIconSheet.GamePath]);
        if (files[table] is not { } tableBytes)
            throw new InvalidDataException($"The game has no {table}.");

        var dat = new Dat64(tableBytes);
        MinimapIconSheet? sheet = null;
        string? problem = null;
        try
        {
            sheet = files[MinimapIconSheet.GamePath] is { } dds ? MinimapIconSheet.Decode(dds) : null;
            if (sheet is null)
                problem = $"The game has no {MinimapIconSheet.GamePath}.";
        }
        catch (InvalidDataException e)
        {
            problem = e.Message;
        }

        var icons = new List<MinimapIconPicture>(dat.RowCount);
        for (var row = 0; row < dat.RowCount; row++)
            icons.Add(new MinimapIconPicture(row, dat.String(row, 0), sheet?.Cell(row)));
        return (icons, problem);
    }
}
