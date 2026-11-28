using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using WorldGen.Core;

public sealed partial class WorldGenRuntime
{
    // Focused integration check: the production settings, credential store,
    // HTTP client, streamed speech decoder and authoritative decision contract.
    IEnumerator CheckOpenAiRuntime()
    {
        QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
        string output=Argument("--worldgen-output","");Directory.CreateDirectory(output);
        var report=new List<string>();
        void Check(bool ok,string text)
        {
            if(!ok){report.Add("FAIL "+text);File.WriteAllLines(Path.Combine(output,"checks.txt"),report);Debug.LogError("OPENAI "+text);Application.Quit(1);throw new InvalidOperationException(text);}
            report.Add("PASS "+text);
        }
        IEnumerator Await(Task task)
        {
            double deadline=Time.realtimeSinceStartupAsDouble+190;
            while(!task.IsCompleted&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            Check(task.IsCompleted&&!task.IsFaulted&&!task.IsCanceled,task.IsFaulted?task.Exception.GetBaseException().Message:"API request completed");
        }
        string originalPath=NpcModelClient.ConfigPath;
        byte[] original=File.Exists(originalPath)?File.ReadAllBytes(originalPath):null;
        var settings=NpcModelClient.LoadSettings();settings.SelectOpenAi();settings.Enabled=true;
        NpcModelClient.TestSettingsPath=Path.Combine(output,"settings.json");
        try
        {
            Check(!string.IsNullOrWhiteSpace(NpcOpenAiCredentials.Load()),"Windows credential is available independently of environment variables");
            NpcModelClient.SaveSettings(settings);screen="Options";settingsCategory=8;ReloadAiDraft();
            Check(aiDraft.UseOpenAi&&aiDraft.OpenAiModel=="gpt-5.6-luna"&&aiDraft.OpenAiReasoning=="none","AI settings round-trip selects Luna without reasoning");
            var test=TestAiForSettings();yield return Await(test);var client=SettingsAiClient;
            Check(client.OwnedProcessId==0&&client.Config.InferenceFps==0,"Cloud reply launches no local host and imposes no local inference FPS cap");
            Check(client.LastFirstSpeechSeconds>0&&client.LastGeneratedTokens>0&&client.LastPromptTokens>0&&test.Result.Contains("Reply:"),"Menu receives streamed speech, token usage and a validated game decision");
            string first=test.Result;
            var current=new NpcDialogueTurn{Speaker=200,Name="Naru",Text="Who is my mate?"};
            var conversation=client.Ask("YOU: Aru, gathering dry branches. SPEAKER: Naru, your bandmate, age 27. Naru's mate is Tava. Target player is Naru, standing 2m away.","[\"player\",\"camp\",\"none\"]",Array.Empty<NpcDialogueTurn>(),current);
            bool sawPartial=false;
            while(!conversation.IsCompleted){if(client.StreamedSpeech.Length>0)sawPartial=true;yield return null;}
            yield return Await(conversation);
            var decision=JsonUtility.FromJson<NpcDecision>(conversation.Result);
            Check(decision!=null&&decision.Validate(new[]{"player","camp","none"})&&decision.speech.Contains("Tava"),"Production conversation prompt retains supplied personal facts and legal actions");
            Check(sawPartial,"Speech becomes available before the response completes");
            Check(original==null?!File.Exists(originalPath):File.ReadAllBytes(originalPath).SequenceEqual(original),"Isolated review preserves the owner's AI preferences");
            aiNotice=first+"\nConversation: "+decision.speech;settingsScroll=Vector2.zero;
            yield return new WaitForEndOfFrame();
            var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(output,"openai-settings.png"),image.EncodeToPNG());Destroy(image);
            File.WriteAllText(Path.Combine(output,"receipt.txt"),"Model: "+client.Config.OpenAiModel+"\nBackend: "+client.BackendInfo+"\nMenu: "+first+"\nConversation: "+decision.speech+"\nFirst speech seconds: "+client.LastFirstSpeechSeconds+"\nTotal seconds: "+client.LastSeconds+"\nInput tokens: "+client.LastPromptTokens+"\nOutput tokens: "+client.LastGeneratedTokens+"\nOwned local process: "+client.OwnedProcessId+"\nFunctional integration only; not an FPS benchmark.\n");
            File.WriteAllLines(Path.Combine(output,"checks.txt"),report);
        }
        finally{DisposeAiPreview();NpcModelClient.TestSettingsPath=null;}
        Application.Quit(0);
    }
}
