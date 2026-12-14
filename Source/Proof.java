import java.io.*;
import java.util.*;
import java.nio.charset.StandardCharsets;
import org.languagetool.JLanguageTool;
import org.languagetool.language.AmericanEnglish;
import org.languagetool.rules.RuleMatch;

// Base64 frames avoid line-ending and code page changes on Windows.
public final class Proof {
    static String encode(String s) {
        return Base64.getEncoder().encodeToString(s.getBytes(StandardCharsets.UTF_8));
    }
    public static void main(String[] args) throws Exception {
        PrintStream out = System.out;
        System.setOut(System.err);
        JLanguageTool checker = new JLanguageTool(org.languagetool.Languages.getLanguageForShortCode("en-US"));
        BufferedReader in = new BufferedReader(new InputStreamReader(System.in,StandardCharsets.US_ASCII));
        String line;
        while ((line=in.readLine())!=null) {
            try {
                String text = new String(Base64.getDecoder().decode(line),StandardCharsets.UTF_8);
                int n=0;
                for(RuleMatch m:checker.check(text)) {
                    List<String> fixes=m.getSuggestedReplacements();
                    if(m.getToPos()<=m.getFromPos() || fixes.isEmpty()) continue;
                    out.println("M\t"+m.getFromPos()+"\t"+m.getToPos()+"\t"+
                        encode(m.getRule().isDictionaryBasedSpellingRule()?"Spelling":m.getRule().getCategory().getName())+
                        "\t"+encode(m.getMessage().replaceAll("<[^>]+>",""))+
                        "\t"+encode(fixes.get(0)));
                    if(++n>=75) break;
                }
                out.println("DONE");
            } catch(Exception e) { out.println("ERROR"); }
            out.flush();
        }
    }
}

