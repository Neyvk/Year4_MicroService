using System.Net;
using System.Net.Sockets;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;

const int port = 5000;

if (args.Length == 0 || args[0].Equals("help", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine("Запуск сервера: dotnet run -- server");
    Console.WriteLine("Запуск клиента: dotnet run -- client [имя]");
    return;
}

if (args[0].Equals("server", StringComparison.OrdinalIgnoreCase))
{
    await RunServerAsync();
}
else if (args[0].Equals("client", StringComparison.OrdinalIgnoreCase))
{
    await RunClientAsync(args.Length > 1 ? args[1] : "Клиент");
}
else
{
    Console.WriteLine("Неизвестный режим. Используйте server или client.");
}

async Task RunServerAsync()
{
    var listener = new TcpListener(IPAddress.Loopback, port);
    listener.Start();
    Console.WriteLine($"Сервер запущен: 127.0.0.1:{port}");
    Console.WriteLine("Команды клиента: ADD текст и LIST");

    var notes = new List<string>();
    var notesLock = new object();

    while (true)
    {
        var client = await listener.AcceptTcpClientAsync();
        _ = HandleClientAsync(client, notes, notesLock);
    }
}

async Task HandleClientAsync(TcpClient client, List<string> notes, object notesLock)
{
    Console.WriteLine($"Подключение: {client.Client.RemoteEndPoint}");
    using (client)
    using (var stream = client.GetStream())
    using (var reader = new StreamReader(stream, Encoding.UTF8))
    using (var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true })
    {
        await writer.WriteLineAsync("OK Привет! Доступны команды ADD текст и LIST.");
        string? command;
        while ((command = await reader.ReadLineAsync()) is not null)
        {
            var answer = ProcessCommand(command, notes, notesLock);
            await writer.WriteLineAsync(answer);
        }
    }
}

string ProcessCommand(string command, List<string> notes, object notesLock)
{
    if (command.StartsWith("ADD ", StringComparison.OrdinalIgnoreCase))
    {
        var note = command[4..].Trim();
        if (note.Length == 0) return "ERROR Текст записи пустой";
        lock (notesLock) notes.Add(note);
        return "OK Запись добавлена";
    }

    if (command.Equals("LIST", StringComparison.OrdinalIgnoreCase))
    {
        lock (notesLock)
        {
            return notes.Count == 0
                ? "OK Записей пока нет"
                : "OK " + string.Join(" | ", notes.Select((note, i) => $"{i + 1}. {note}"));
        }
    }

    return "ERROR Неизвестная команда";
}

async Task RunClientAsync(string name)
{
    using var client = new TcpClient();
    await client.ConnectAsync(IPAddress.Loopback, port);
    using var stream = client.GetStream();
    using var reader = new StreamReader(stream, Encoding.UTF8);
    using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };

    Console.WriteLine($"{name}: {await reader.ReadLineAsync()}");
    Console.WriteLine("Введите ADD текст, LIST или EXIT:");
    while (true)
    {
        Console.Write($"{name}> ");
        var command = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(command)) continue;
        if (command.Equals("EXIT", StringComparison.OrdinalIgnoreCase)) break;
        await writer.WriteLineAsync(command);
        Console.WriteLine(await reader.ReadLineAsync());
    }
}
