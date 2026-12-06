// The name to show for a player. Bots travel over the network as "Bot N" (language-free, set by BotFill);
// here they become "Bot N" in English and "روبوت N" in Arabic (bot_name in GameLocalization.csv).
// Real player names are shown as they are.
public static class PlayerNames
{
    const string BotPrefix = "Bot ";
    const string BotKey = "bot_name";

    public static string Display(string rawName, bool isBot)
    {
        if (isBot && rawName != null && rawName.StartsWith(BotPrefix) &&
            int.TryParse(rawName.Substring(BotPrefix.Length), out int number))
            return UIText.Format(BotKey, number);
        return rawName;
    }

    public static string Of(PlayerMatchState car) => Display(car.DisplayName.ToString(), car.IsBot);
}
