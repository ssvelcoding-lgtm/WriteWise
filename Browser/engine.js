/* Offsets are UTF-16 indices, matching textarea.selectionStart. */
function analyze(text) {
  const issues = [];
  const protectedText = /(?:https?:\/\/|www\.)\S+|(?<!\S)\S+@\S+|`[^`\n]+`/gi;
  const input = text.replace(protectedText, s => '•'.repeat(s.length));
  function rule(category, title, pattern, replacement, reason) {
    for (const match of input.matchAll(pattern)) {
      const [original] = match, start = match.index, end = start + original.length;
      if (issues.some(x => start < x.end && end > x.start)) continue;
      let fix = typeof replacement === 'function' ? replacement(...match) : replacement;
      if (/^[A-Z]{2,}$/.test(original)) fix = fix.toUpperCase();
      else if (/^[A-Z]/.test(original)) fix = fix[0].toUpperCase() + fix.slice(1);
      if (fix !== original) issues.push({category,title,start,end,original,fix,reason});
    }
  }
  const spelling = {
    teh:'the',recieve:'receive',recieved:'received',recieving:'receiving',
    definately:'definitely',definitly:'definitely',seperate:'separate',alot:'a lot',
    succesful:'successful',succesfully:'successfully',adress:'address',adn:'and',
    thier:'their',wierd:'weird',becuase:'because',buisness:'business',writting:'writing',
    occured:'occurred',untill:'until',tommorow:'tomorrow',tommorrow:'tomorrow',
    accomodate:'accommodate',neccessary:'necessary',necesary:'necessary',acheive:'achieve',
    beleive:'believe',enviroment:'environment',grammer:'grammar',
    independant:'independent',responsability:'responsibility',mispelled:'misspelled',
    langauge:'language',sentance:'sentence',freind:'friend',peice:'piece',
    dont:"don't",doesnt:"doesn't",didnt:"didn't",isnt:"isn't",couldnt:"couldn't",
    wouldnt:"wouldn't",shouldnt:"shouldn't",havent:"haven't",wasnt:"wasn't",im:"I'm"
  };
  rule('Spelling','Check spelling',new RegExp('\\b('+Object.keys(spelling).join('|')+')\\b','gi'),
    word=>spelling[word.toLowerCase()],'Check this common spelling or missing apostrophe.');
  rule('Grammar','Capitalize I',/\bi\b/g,'I','Capitalize the first-person pronoun.');
  rule('Grammar','Repeated word',/\b(the|a|an|to|of|in|on|for|and|with|is|are|you|we|it|this|that|from)[ \t]+\1\b/gi,
    (_,word)=>word,'Check whether the repetition is intentional.');
  const base = {knows:'know',likes:'like',goes:'go',has:'have',does:'do',wants:'want',works:'work',needs:'need',writes:'write'};
  rule('Grammar','Verb agreement',/\b(he|she|it) (?:don['’]t|doesn['’]t) (knows|likes|goes|has|does|wants|works|needs|writes)\b/gi,
    (_,s,v)=>s+" doesn't "+base[v.toLowerCase()],"Use doesn't followed by the base verb.");
  for(const [pattern,verb] of [
    [/\b(he|she|it) don['’]t\b/gi,"doesn't"],[/\b(he|she|it) have\b/gi,'has'],
    [/\b(he|she|it|this) are\b/gi,'is'],[/\b(we|you|they|these|those) is\b/gi,'are'],
    [/\b(we|you|they|I) has\b/gi,'have'],[/\b(I) (?:is|are)\b/gi,'am'],
    [/\b(we|they|you|I) doesn['’]t\b/gi,"don't"]])
    rule('Grammar','Verb agreement',pattern,(_,s)=>s+' '+verb,'Match the verb to its subject.');
  const past={wrote:'write',went:'go',saw:'see',did:'do',took:'take',knew:'know',ate:'eat',made:'make',came:'come'};
  rule('Grammar','Verb form',/\b(to|did|didn['’]t|can|could|should|will|would) (wrote|went|saw|did|took|knew|ate|made|came)\b/gi,
    (_,a,b)=>a+' '+past[b.toLowerCase()],'Use the base form of the verb here.');
  rule('Grammar','Article choice',/\ba(?= (?:apple|idea|example|hour|honest|email|issue|error|opportunity|important|interesting|update)\b)/gi,'an','Use an before a vowel sound.');
  rule('Grammar','Article choice',/\ban(?= (?:book|university|user|useful|meeting|project|new|unique)\b)/gi,'a','Use a before a consonant sound.');
  rule('Grammar','Language name',/\benglish\b/g,'English','Capitalize language names.');
  rule('Punctuation','Extra space',/[ \t]+([,;.!?])/g,(_,p)=>p,'Remove the space before punctuation.');
  rule('Punctuation','Missing space',/(?:[,;!?]|\.(?=[A-Z][a-z]))(?=[a-zA-Z])/g,p=>p+' ','Add a space after punctuation.');
  for(const [phrase,short] of Object.entries({
    'in order to':'to','due to the fact that':'because','at this point in time':'now',
    'in the event that':'if','a large number of':'many','each and every':'each',
    'in spite of the fact that':'although','prior to':'before','at the present time':'now',
    'for the purpose of':'for','with regard to':'about','make a decision':'decide',
    'take into consideration':'consider','in close proximity to':'near','end result':'result',
    'on a daily basis':'daily','please be advised that':'please note that'
  })) rule('Clarity','Shorter wording',new RegExp('\\b'+phrase+'\\b','gi'),short,'Consider a shorter phrase if it preserves your meaning.');
  return issues.sort((a,b)=>a.start-b.start);
}
if(typeof module!=='undefined') module.exports=analyze;

