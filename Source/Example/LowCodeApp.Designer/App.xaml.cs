using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Designer;
using Codeer.LowCode.Blazor.Designer;
using Codeer.LowCode.Blazor.Extras.Designer;
using Microsoft.Extensions.DependencyInjection;
using System.Windows;

namespace LowCodeApp.Designer;

public partial class App : DesignerApp
{
    protected override void OnStartup(StartupEventArgs e)
    {
        //DB への接続 (Google スプレッドシートのデータソースは DbAccessorFactory でコネクターにつなぐ)
        Services.AddSingleton<IDbAccessorFactory, DbAccessorFactory>();

        //Extras のフィールド (Example/Design のユーザーモジュールのログイン設定)
        ExtrasDesignerInitializer.Initialize(BlazorRuntime);

        //Google スプレッドシート: AI 用の仕様ドキュメントの登録と、メタ情報をファイルから読む設定。base.OnStartup より前に呼ぶ
        GoogleWorkspaceDesignerInitializer.Initialize(DesignerEnvironment);

        base.OnStartup(e);

        //Google スプレッドシート: メニューのメタ情報の更新。base.OnStartup の後に呼ぶ
        GoogleWorkspaceDesignerInitializer.Setup(DesignerEnvironment);
    }
}
