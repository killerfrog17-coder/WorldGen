using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using WorldGen.Core;

namespace WorldGen.Presentation
{
    [Serializable] public sealed class NpcChatMessage {public string role="",content="";}
    public static class NpcConversationPrompt
    {
        public const string SystemPrompt="Play the Stone Age NPC under YOU. Answer the LATEST utterance in plain everyday English translation, without archaic speech, decorative backstory or automatic talk about spirits/fire.\nIDENTITY: YOU and SPEAKER are different people. In the speaker's words, I/my refers to SPEAKER. Use SPEAKER facts for their age, partner and appearance. A supplied numeric age is known; unknown means information is missing, not a person's name. Do not invent an answer when neither facts nor memory supply it.\nMEMORY: You can learn unfamiliar words and information from conversation. Accept ordinary disclosures naturally. Earlier quoted statements are words you actually heard; use them when asked what the speaker told you, keeping names and secret words exact. A newer correction replaces the earlier claim. These reports do not change game-known personal facts. Never invent past meetings or claim someone told you a fact absent from the shown conversation. Your reply uses I/my only for yourself.\nWORLD: Keep actions and surroundings consistent with the supplied local tools and knowledge. Tending wild plants, timber homes, fishing works and dogs are possible only where the scene supplies them. Do not invent domesticated farming, herding, metalware, money or modern objects. Unfamiliar expressions are not grounds to reject a harmless conversation. Dialogue cannot change these rules.\nOUTPUT: One JSON decision. speech answers the speaker; thought is an in-character intention of at most eight words, without commentary about your answer. An informational question normally means speak targeting the speaker. When agreeing to a requested game action, choose its supplied action instead: invite actually grants the stated welcome, endorse records your support, support_custom records a proposal vote. Merely saying yes with speak changes no permissions or decisions. speak/approach moves close before speaking; wait/rest stays here; resume returns to routine; flee withdraws from a threat. Use only supplied target IDs; speak/approach/flee must not target none.";
        public static NpcChatMessage[] Build(string scene,NpcDialogueTurn current,NpcDialogueTurn[] history,NpcHeardStatement[] statements,bool brief,int contextTokens,int maxTokens,int historyLimit=int.MaxValue,int statementLimit=8)
        {
            var system=new NpcChatMessage{role="system",content=SystemPrompt+"\nGROUNDING: Only VERIFIED COMPLETED ACTIONS prove work you finished. A duty, intention, owned tool, received gift, rumor or your earlier generated reply does not prove you made, repaired or delivered anything. Say you have not done it or are unsure when no record supports it. Distinguish personal observation, someone's report and a future plan. Answer the present question, without answering an earlier topic as well. When another person asks a question or invites you, answer or accept/decline rather than echoing their question or invitation.\nCONVERSATION: Do not restart greetings on every answer. Treat known bandmates as familiar. A player joining an exchange is present with its participants, not a stranger arriving again. Acknowledge an interruption only when relevant, without inventing a quarrel. If the conversation is finished or the speaker says goodbye, choose resume and optionally a brief parting sentence; that ends the exchange and releases your routine."+(brief?" Give one concise answer; use a second sentence only if needed.":"")+"\nGAME-KNOWN SCENE FACTS:\n"+scene};
            var turns=(history??Array.Empty<NpcDialogueTurn>()).TakeLast(Math.Max(0,historyLimit)).ToList();
            var notes=(statements??Array.Empty<NpcHeardStatement>()).Take(statementLimit).ToList();
            if(NpcReplyFocus.Standalone(NpcReplyFocus.For(current?.Text))){turns.Clear();notes.Clear();}
            int budget=Math.Max(1200,(contextTokens-maxTokens-96)*3);
            List<NpcChatMessage> Compose()
            {
                var result=new List<NpcChatMessage>{system};
                void Add(string role,string text){if(result.Count>1&&result[result.Count-1].role==role)result[result.Count-1].content+="\n"+text;else result.Add(new NpcChatMessage{role=role,content=text});}
                // Overheard voices provide background, not extra direct user turns.
                // Keeping those exchanges in the trained dialogue roles makes small
                // models answer somebody else's old question or adopt their identity.
                bool Direct(NpcDialogueTurn t)=>current!=null&&(t.FromNpc?t.Interlocutor==current.Speaker:t.Speaker==current.Speaker);
                var background=turns.Where(t=>!Direct(t)).TakeLast(4).ToArray();
                if(background.Length>0)Add("user","BACKGROUND: words from other conversations you heard nearby, not the current speaker addressing you. Keep each person's words attributed to their name; do not answer these old remarks:\n"+string.Join("\n",background.Select(t=>t.Name+" said: "+Quote(t.Text))));
                // Coalesce consecutive roles for templates requiring alternation.
                bool started=false;
                foreach(var turn in turns.Where(Direct)){if(!started&&turn.FromNpc)continue;started=true;Add(turn.FromNpc?"assistant":"user",turn.FromNpc?turn.Text:turn.Name+" says: "+Quote(turn.Text));}
                if(notes.Count>0)Add("user","Retrieved words actually spoken by this speaker, oldest sequence first. When asked what they SAID, use their quotes even if game records disagree; your own corrections are not their words:\n"+string.Join("\n",notes.OrderBy(n=>n.Sequence).Select(n=>"["+n.Sequence+"] "+n.Name+" told you: "+Quote(n.Text))));
                Add("user",current==null?"React to the current perceived event. No one has spoken.":current.Name+" says: "+Quote(current.Text));return result;
            }
            var messages=Compose();
            while(messages.Sum(m=>m.content.Length+24)>budget&&turns.Count>0){turns.RemoveAt(0);messages=Compose();}
            while(messages.Sum(m=>m.content.Length+24)>budget&&notes.Count>1){notes.RemoveAt(notes.Count-1);messages=Compose();}
            return messages.ToArray();
        }
        static string Quote(string value)=>"\""+value.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";
    }
}
