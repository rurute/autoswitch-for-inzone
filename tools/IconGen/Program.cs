using System.Text;
using AutoSwitch.App;

// アプリのアイコン（src/AutoSwitch.App/app.ico）を、トレイの「接続中」の描画から書き出す開発用コンソール。製品には含めない（Issue #14）。
// 絵柄（TrayIcons の描画）を変えたら、これを動かして app.ico を作り直し、commit する。作り直し忘れは IconFileTests が見つける。
// 使い方: dotnet run --project tools/IconGen [出力のパス]
//   出力のパスを省くと、カレントディレクトリから AutoSwitchForInzone.sln のあるところまでさかのぼり、その下の src\AutoSwitch.App\app.ico に書く
// 終了コード: 0 = 書いた、2 = リポジトリが見つからない

Console.OutputEncoding = Encoding.UTF8;

string path;
if (args.Length > 0)
{
    path = Path.GetFullPath(args[0]);
}
else
{
    var dir = new DirectoryInfo(Environment.CurrentDirectory);
    while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AutoSwitchForInzone.sln")))
    {
        dir = dir.Parent;
    }

    if (dir is null)
    {
        Console.Error.WriteLine("Usage: IconGen [output path]   （省くと、リポジトリの src\\AutoSwitch.App\\app.ico に書く。リポジトリの中で実行すること）");
        return 2;
    }

    path = Path.Combine(dir.FullName, "src", "AutoSwitch.App", "app.ico");
}

var bytes = IconFile.Write(IconFile.RenderAppIcon());
File.WriteAllBytes(path, bytes);
Console.WriteLine($"{path}: {bytes.Length:N0} bytes, {string.Join(", ", IconFile.Sizes)} px");
return 0;
