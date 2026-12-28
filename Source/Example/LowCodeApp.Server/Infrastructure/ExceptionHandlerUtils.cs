using Codeer.LowCode.Blazor;
using Codeer.LowCode.Blazor.Connectors.GoogleWorkspace.Server;
using Codeer.LowCode.Blazor.DataIO;
using Codeer.LowCode.Blazor.DbAccess;
using Codeer.LowCode.Blazor.Jobs;
using Microsoft.AspNetCore.Diagnostics;
using System.Net;

namespace LowCodeApp.Server.Infrastructure
{
    /// <summary>
    /// 例外を利用者に返すときの方針。本体の例外 (LowCodeException。検証・楽観ロック・権限などの利用者向けの文言) はそのまま、
    /// 一意制約違反は利用者向けの文言に、それ以外 (DB の例外など。表名や値を含む) は開発時だけ原文、本番は固定の文言 + リクエスト Id (原文はログで引く)。
    /// 保存が失敗しても Google スプレッドシートに書き込み済みのレコードは取り消されないので、どのレコードが残ったかを書き添える (開発時・本番とも)。
    /// </summary>
    public static class ExceptionHandlerUtils
    {
        /// <summary>開発時か (Program.cs が入れる)。リクエストの外で動くジョブが、原文を返してよいかを決めるのに使う。</summary>
        public static bool IsDevelopment { get; set; }

        //未処理の例外 (一覧の読み出しなど)。原文 (例外の全文) は UseExceptionHandler がログに出す。
        //その行には、ログにスコープを出す設定でないと要求の Id が付かないので、画面に出す Id (TraceIdentifier) と例外の文言を結ぶ行を、ここで 1 行出す
        public static void UseExceptionHandlerSendToFront(this WebApplication app)
        {
            app.UseExceptionHandler(errorApp =>
            {
                errorApp.Run(async context =>
                {
                    var ex = context.Features.Get<IExceptionHandlerPathFeature>()?.Error;
                    if (ex == null) return;
                    if (!IsUserFacing(ex))
                    {
                        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(ExceptionHandlerUtils))
                            .LogError("Request failed. TraceIdentifier={TraceIdentifier} {ExceptionType}: {ExceptionMessage}", context.TraceIdentifier, ex.GetType().FullName, ex.GetMessages().ReplaceLineEndings(" / "));
                    }
                    context.Response.ContentType = "text/plain";
                    context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                    var message = ToClientMessage(ex, context);
                    //Google の API の回数の上限 (429)。本番の文言は「サーバーでエラー」で、待てば直ることが分からないので、文言を先に付ける
                    if (IsThrottled(ex)) message = ThrottledText + " " + message;
                    await context.Response.WriteAsync(message);
                });
            });
        }

        //保存の結果 (ModuleSubmitResult.ExceptionMessage)。保存の失敗は例外にならないので原文はここでログに出す
        public static List<ModuleSubmitResult> ToClientMessage(this List<ModuleSubmitResult> results, HttpContext context)
        {
            var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(ExceptionHandlerUtils));
            foreach (var ex in results.Select(e => e.Exception).OfType<Exception>().Distinct().Where(e => !IsUserFacing(e)))
            {
                logger.LogError(ex, "Submit failed. TraceIdentifier={TraceIdentifier}", context.TraceIdentifier);
            }
            foreach (var result in results.Where(e => e.Exception != null))
            {
                result.ExceptionMessage = ToClientMessage(result.Exception!, context);
                //書く値・タブの中身の問題 (型に合わない値・数式の列・見出しの変更・Google が断った 400)。本番の文言は「サーバーでエラー」で入力やタブの問題だと分からないので、見直すように伝える
                if (IsRejectedByGoogleSheets(result.Exception)) result.ExceptionMessage = RejectedByGoogleSheetsText + " " + result.ExceptionMessage;
                //書き込む権限が無い (共有が「閲覧者」・保護された範囲にサービス アカウントが入っていない)。入力の問題ではないので、管理者に伝えてもらう
                else if (IsForbidden(result.Exception)) result.ExceptionMessage = ForbiddenText + " " + result.ExceptionMessage;
                //ほかの行とキーが重なった・ほかの人がタブを変えている途中だった (行の並べ替え・挿入・キーの変更)。何も書いていないので、見直してやり直してもらう
                else if (IsConflict(result.Exception)) result.ExceptionMessage = ConflictText + " " + result.ExceptionMessage;
                //書けたか分からない (開発時は原文だけになるので、利用者向けの文言を先に付ける。本番の文言は ToClientMessage がこれにする)
                else if (IsWriteResultUnknown(result.Exception) && !result.ExceptionMessage.StartsWith(WriteResultUnknownText, StringComparison.Ordinal))
                    result.ExceptionMessage = WriteResultUnknownText + " " + result.ExceptionMessage;
                //Google の API の回数の上限 (429)。Google が要求を受け付けていないので、何も書いていない。待ってやり直してもらう
                else if (IsThrottled(result.Exception)) result.ExceptionMessage = ThrottledWriteText + " " + result.ExceptionMessage;
            }
            foreach (var result in results.Where(e => e.UnrevertedRecords.Count != 0 && !string.IsNullOrEmpty(e.ExceptionMessage)))
            {
                result.ExceptionMessage += " " + UnrevertedRecordsText(result.UnrevertedRecords);
            }
            return results;
        }

        //デザイナで作った Job の失敗 (画面の通知と、コマンドラインの標準エラーに出る文言)。方針は保存の失敗と同じ。
        //原文 (スクリプトの位置・DB の例外) はスクリプトの Logger の出力にある (コマンドラインは標準出力、プロセス内実行はアプリのログ)
        public static string ToClientMessage(this JobExecutionResult result)
        {
            if (result.Exception is LowCodeException) return result.Exception.Message;
            if (result.Exception != null && DbErrors.IsUniqueViolation(result.Exception)) return "同じ値のデータが既にあります。";
            if (IsDevelopment) return result.Error ?? string.Empty;
            if (IsWriteResultUnknown(result.Exception)) return WriteResultUnknownText;
            if (IsThrottled(result.Exception)) return ThrottledText;
            return "ジョブでエラーが発生しました。";
        }

        //Google スプレッドシートは保存のトランザクションに入らない (1 件ずつ確定する)。失敗した保存の中で書き込み済みのレコードは残るので、確かめてもらう
        static string UnrevertedRecordsText(IEnumerable<ChangedRecord> records)
            => "次のレコードは Google スプレッドシートに書き込み済みです (取り消されません): " +
                string.Join("、", records.Select(e => $"{e.ModuleName} {e.Id} ({KindText(e.Kind)})")) + "。";

        static string KindText(ChangedRecordKind kind) => kind switch
        {
            ChangedRecordKind.Add => "追加",
            ChangedRecordKind.Update => "更新",
            ChangedRecordKind.Delete => "削除",
            ChangedRecordKind.Undelete => "削除の取り消し",
            _ => kind.ToString(),
        };

        //利用者の操作で普通に起きる失敗 (ログに残すものではない)
        static bool IsUserFacing(Exception ex) => ex is LowCodeException || DbErrors.IsUniqueViolation(ex);

        static string ToClientMessage(Exception ex, HttpContext context)
        {
            if (ex is LowCodeException) return ex.Message;
            if (DbErrors.IsUniqueViolation(ex)) return "同じ値のデータが既にあります。";
            if (context.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment()) return ex.GetMessages();
            if (IsWriteResultUnknown(ex)) return $"{WriteResultUnknownText}(Id: {context.TraceIdentifier})";
            return $"サーバーでエラーが発生しました。(Id: {context.TraceIdentifier})";
        }

        //Google スプレッドシートに書き込みを送ったが応答を受け取れなかった (書けたかどうか分からない)。行を消している途中にほかの人が行を動かして、別の行を消したとき・更新の直前に行の中身が入れ替わって、別のレコードに書いたとき・足した行が、表の下でなく見出しの行の位置に入ったときもこれ。
        //そのまま保存し直すと二重に作ることがあるので、本番でも固定の文言に丸めずに伝える (原文はログ)
        const string WriteResultUnknownText = "Google スプレッドシートへの書き込みの結果を確認できませんでした。書き込まれているか (ほかの行が変わっていないか) をスプレッドシートの変更履歴で確かめてから、操作し直してください。";

        const string RejectedByGoogleSheetsText = "Google スプレッドシートに保存できませんでした。入力した値の形式と、スプレッドシートのタブ (見出し・数式の列・セルの値) を確かめてください。";

        //終わりの 1 文は、やり直しても直らない形のため (書ける列の見出しのセルを数式に変えた表は、メタ情報を更新するまで、更新がいつも Conflict になる。原因はログに出る)
        const string ConflictText = "Google スプレッドシートに保存できませんでした。ほかの行とキーが重なっているか、保存の途中でほかの人が行か列を動かしました。この行は書き込んでいません。キーを確かめるか、再読み込みしてからやり直してください。何度やり直しても同じときは、管理者に連絡してください。";

        static bool IsRejectedByGoogleSheets(Exception? ex) => Find(ex, GoogleWorkspaceErrorKind.InvalidRequest);

        const string ForbiddenText = "Google スプレッドシートに書き込む権限がありません。この行は書き込んでいません。管理者に、スプレッドシートの共有と、保護された範囲の「編集できるユーザー」にサービス アカウントが入っているかを確かめてもらってください。";

        static bool IsForbidden(Exception? ex) => Find(ex, GoogleWorkspaceErrorKind.Forbidden);

        static bool IsConflict(Exception? ex) => Find(ex, GoogleWorkspaceErrorKind.Conflict);

        static bool IsWriteResultUnknown(Exception? ex) => Find(ex, GoogleWorkspaceErrorKind.WriteResultUnknown);

        //Google の API の回数の上限 (HTTP 429。スプレッドシートの API は、サービス アカウントごとに読み出し・書き込みとも 1 分に 60 回)。
        //コネクターが 30 秒ほど待ってやり直しても通らなかったとき。利用者の全員で分け合う上限なので、利用者には、待ってやり直すことだけを伝える
        const string ThrottledText = "Google の API の回数の上限に達しました。1 分ほど待ってから、操作し直してください。";

        const string ThrottledWriteText = "Google の API の回数の上限に達しました。この行は書き込んでいません。1 分ほど待ってから、保存し直してください。";

        static bool IsThrottled(Exception? ex)
            => Outermost(ex) is { Kind: GoogleWorkspaceErrorKind.ServiceUnavailable } e && (int?)e.StatusCode == 429;

        static bool Find(Exception? ex, GoogleWorkspaceErrorKind kind) => Outermost(ex)?.Kind == kind;

        //失敗の種類は、いちばん外側の GoogleWorkspaceException で見る。コネクターは、種類を言い換えるときに、元の例外を内側に持つ
        //(行が動いて断られた削除は、Google の 400 を内側に持つ Conflict。目印を付けられなかった書き込みは、結果不明を内側に持つ「何も書いていない」)。
        //内側まで種類を探すと、言い換える前の種類の文言を出してしまう
        static GoogleWorkspaceException? Outermost(Exception? ex)
        {
            for (; ex != null; ex = ex.InnerException)
            {
                if (ex is GoogleWorkspaceException e) return e;
            }
            return null;
        }

        static string GetMessages(this Exception? ex)
        {
            var list = new List<string>();
            while (ex != null)
            {
                list.Add(ex.Message);
                ex = ex.InnerException;
            }
            return string.Join(Environment.NewLine, list);
        }
    }
}
