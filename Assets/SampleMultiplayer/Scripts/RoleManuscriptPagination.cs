using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Mumi.SampleMultiplayer
{
    public static class RoleManuscriptPagination
    {
        public sealed class Leaf { public int start,end; public string text; }
        private static readonly Regex Tags=new Regex(@"</?(?:b|i|size|color)(?:=[^>]*)?>",RegexOptions.IgnoreCase);
        public static Leaf[] Paginate(string source,Func<string,bool> fits)
        {
            source=source??"";var boundaries=new List<int>{0};
            for(int i=0;i<source.Length;)
            {
                var tag=Tags.Match(source,i);
                if(tag.Success && tag.Index==i)i+=tag.Length;
                else i+=char.IsHighSurrogate(source[i]) && i+1<source.Length && char.IsLowSurrogate(source[i+1])?2:1;
                boundaries.Add(i);
            }
            var pages=new List<Leaf>();int cursor=0;
            while(cursor<boundaries.Count-1)
            {
                int lo=cursor+1,hi=boundaries.Count-1,best=cursor+1;
                while(lo<=hi)
                {
                    int mid=(lo+hi)/2;
                    if(fits(Format(source,boundaries[cursor],boundaries[mid]))){best=mid;lo=mid+1;}else hi=mid-1;
                }
                int start=boundaries[cursor],end=boundaries[best];
                if(end<source.Length)
                {
                    int split=source.LastIndexOf("\n\n",Math.Max(start,end-1),Math.Max(0,end-start),StringComparison.Ordinal);
                    if(split>=start+(end-start)*.55f)end=split+2;
                    else {split=source.LastIndexOf('\n',Math.Max(start,end-1),Math.Max(0,end-start));if(split>=start+(end-start)*.7f)end=split+1;}
                    var heading=Regex.Match(source.Substring(start,end-start),@"(?:^|\n\n)(<b>[^\n<]+</b>\s*)$");
                    if(heading.Success && heading.Index>0)end=start+heading.Index;
                }
                int next=boundaries.BinarySearch(end);if(next<=cursor)next=best;end=boundaries[next];
                pages.Add(new Leaf{start=start,end=end,text=Format(source,start,end)});cursor=next;
            }
            if(pages.Count==0)pages.Add(new Leaf{start=0,end=0,text=""});return pages.ToArray();
        }
        public static string PlainText(string source)=>Tags.Replace(source??"","");
        private static List<string> OpenTags(string text,int length)
        {
            var tags=new List<string>();
            foreach(Match match in Tags.Matches(text.Substring(0,length)))
            {if(match.Value.StartsWith("</")){if(tags.Count>0)tags.RemoveAt(tags.Count-1);}else tags.Add(match.Value);}
            return tags;
        }
        private static string Format(string source,int start,int end)
        {
            string prefix=string.Concat(OpenTags(source,start));var open=OpenTags(source,end);open.Reverse();
            string suffix=string.Concat(open.Select(tag=>"</"+Regex.Match(tag,@"^<([a-z]+)",RegexOptions.IgnoreCase).Groups[1].Value+">"));
            return prefix+source.Substring(start,end-start)+suffix;
        }
    }
}
