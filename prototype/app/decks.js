// Starter content. Each card is [word, pronunciation, English].
// A card's saved progress is keyed by its word + English, so editing either one resets that card.
// Bangla follows Bangladesh usage (পানি rather than জল).
const DECKS = {
  bn: {
    "First words": [
      ["হ্যাঁ","hyã","yes"],["না","na","no"],["ধন্যবাদ","dhonnobad","thank you"],["দয়া করে","doya kore","please"],
      ["আসসালামু আলাইকুম","assalamu alaikum","hello (Muslim greeting)"],["নমস্কার","nomoshkar","hello (Hindu greeting)"],
      ["কেমন আছেন?","kemon achhen?","How are you? (polite)"],["আমি ভালো আছি","ami bhalo achhi","I am well"],
      ["আপনার নাম কী?","apnar nam ki?","What is your name? (polite)"],["আমার নাম","amar nam","my name (is)"],
      ["মাফ করবেন","maf korben","excuse me, sorry"],["ঠিক আছে","thik achhe","okay, all right"],
      ["আমি বুঝি না","ami bujhi na","I don't understand"],["আবার বলুন","abar bolun","Please say it again"],
      ["ধীরে বলুন","dhire bolun","Please speak slowly"],["আমি বাংলা শিখছি","ami bangla shikhchhi","I am learning Bangla"],
      ["আবার দেখা হবে","abar dekha hobe","See you again"]],
    "People": [
      ["আমি","ami","I"],["তুমি","tumi","you (familiar)"],["আপনি","apni","you (polite)"],["সে","she","he, she"],["আমরা","amra","we"],["তারা","tara","they"],
      ["মা","ma","mother"],["বাবা","baba","father"],["ভাই","bhai","brother"],["বোন","bon","sister"],["বন্ধু","bondhu","friend"],
      ["ছেলে","chhele","boy, son"],["মেয়ে","meye","girl, daughter"],["পরিবার","poribar","family"],["মানুষ","manush","person, people"]],
    "Food": [
      ["পানি","pani","water"],["ভাত","bhat","cooked rice"],["মাছ","machh","fish"],["মাংস","mangsho","meat"],["ডাল","dal","lentils"],["ডিম","dim","egg"],
      ["চা","cha","tea"],["দুধ","dudh","milk"],["ফল","phol","fruit"],["সবজি","shobji","vegetables"],["লবণ","lobon","salt"],["ঝাল","jhal","spicy, hot"],
      ["মিষ্টি","mishti","sweet, a sweet"],["খুব মজা","khub moja","very tasty"],["আমার খিদে পেয়েছে","amar khide peyechhe","I am hungry"]],
    "Actions": [
      ["যাওয়া","jaoa","to go"],["আসা","asha","to come"],["খাওয়া","khaoa","to eat, to drink"],["দেখা","dekha","to see, to watch"],["শোনা","shona","to listen, to hear"],["বলা","bola","to say, to speak"],
      ["পড়া","pora","to read, to study"],["লেখা","lekha","to write"],["করা","kora","to do"],["চাওয়া","chaoa","to want"],["ঘুমানো","ghumano","to sleep"],["কাজ","kaj","work"]],
    "Getting around": [
      ["কোথায়?","kothay?","where?"],["বাড়ি","bari","house, home"],["রাস্তা","rasta","road"],["বাজার","bajar","market"],["ডানে","dane","to the right"],["বামে","bame","to the left"],["সোজা","shoja","straight"],
      ["এখানে","ekhane","here"],["ওখানে","okhane","there"],["দাম কত?","dam koto?","How much is it?"],["টাকা","taka","money, taka"],["রিকশা","riksha","rickshaw"],["আজ","aj","today"],["কাল","kal","tomorrow, yesterday"],["এখন","ekhon","now"]],
    "Numbers": [
      ["এক","ek","one"],["দুই","dui","two"],["তিন","tin","three"],["চার","char","four"],["পাঁচ","pãch","five"],["ছয়","chhoy","six"],["সাত","shat","seven"],["আট","aṭ","eight"],["নয়","noy","nine"],["দশ","dosh","ten"]]
  },
  zh: {
    "Conversation": [
      ["你最近怎么样？","nǐ zuìjìn zěnmeyàng?","How have you been lately?"],["好久不见","hǎojiǔ bú jiàn","long time no see"],["没关系","méi guānxi","it's fine, no worries"],["不好意思","bù hǎoyìsi","excuse me, sorry"],
      ["请再说一遍","qǐng zài shuō yí biàn","Please say that again"],["我听不懂","wǒ tīng bu dǒng","I don't understand (what I hear)"],["慢一点","màn yìdiǎn","a bit slower"],["什么意思？","shénme yìsi?","What does it mean?"],
      ["当然","dāngrán","of course"],["没问题","méi wèntí","no problem"],["我觉得","wǒ juéde","I think, I feel that"],["真的吗？","zhēn de ma?","Really?"],["随便","suíbiàn","as you like, whatever"],["怎么说？","zěnme shuō?","How do you say it?"],["加油","jiāyóu","come on, you can do it"]],
    "Linking words": [
      ["因为","yīnwèi","because"],["所以","suǒyǐ","so, therefore"],["但是","dànshì","but"],["如果","rúguǒ","if"],["已经","yǐjīng","already"],["还是","háishi","or (in questions), still"],["或者","huòzhě","or (in statements)"],
      ["虽然","suīrán","although"],["然后","ránhòu","then, after that"],["一起","yìqǐ","together"],["刚才","gāngcái","just now"],["以后","yǐhòu","after, later"],["以前","yǐqián","before, previously"]],
    "People": [
      ["家人","jiārén","family members"],["朋友","péngyou","friend"],["同事","tóngshì","colleague"],["老师","lǎoshī","teacher"],["孩子","háizi","child"],["哥哥","gēge","older brother"],["姐姐","jiějie","older sister"],["弟弟","dìdi","younger brother"],["妹妹","mèimei","younger sister"],
      ["爷爷","yéye","grandfather (father's side)"],["奶奶","nǎinai","grandmother (father's side)"],["认识","rènshi","to know (a person)"],["聊天","liáotiān","to chat"],["介绍","jièshào","to introduce"]],
    "Food": [
      ["菜单","càidān","menu"],["点菜","diǎncài","to order food"],["米饭","mǐfàn","cooked rice"],["面条","miàntiáo","noodles"],["饺子","jiǎozi","dumplings"],["牛肉","niúròu","beef"],["鸡肉","jīròu","chicken"],["蔬菜","shūcài","vegetables"],["水果","shuǐguǒ","fruit"],
      ["辣","là","spicy"],["好吃","hǎochī","tasty"],["饿","è","hungry"],["渴","kě","thirsty"],["买单","mǎidān","to pay the bill"]],
    "Actions": [
      ["帮忙","bāngmáng","to help"],["准备","zhǔnbèi","to prepare"],["开始","kāishǐ","to start"],["需要","xūyào","to need"],["知道","zhīdào","to know (a fact)"],["忘记","wàngjì","to forget"],["记得","jìde","to remember"],["找","zhǎo","to look for"],["等","děng","to wait"],
      ["打算","dǎsuàn","to plan to"],["决定","juédìng","to decide"],["习惯","xíguàn","to be used to, a habit"],["练习","liànxí","to practise"]],
    "Getting around": [
      ["地铁","dìtiě","subway"],["火车站","huǒchēzhàn","train station"],["机场","jīchǎng","airport"],["怎么走？","zěnme zǒu?","How do I get there?"],["左边","zuǒbian","left side"],["右边","yòubian","right side"],["一直走","yìzhí zǒu","go straight"],["附近","fùjìn","nearby"],
      ["多少钱？","duōshao qián?","How much is it?"],["便宜","piányi","cheap"],["贵","guì","expensive"],["酒店","jiǔdiàn","hotel"],["票","piào","ticket"]]
  }
};
const LETTERS = {
  "Vowels": "অ ô|আ a|ই i|ঈ i (long)|উ u|ঊ u (long)|ঋ ri|এ e|ঐ oi|ও o|ঔ ou",
  "Vowel signs on ক": "কা ka|কি ki|কী ki (long)|কু ku|কূ ku (long)|কৃ kri|কে ke|কৈ koi|কো ko|কৌ kou",
  "Consonants": "ক k|খ kh|গ g|ঘ gh|ঙ ng|চ ch|ছ chh|জ j|ঝ jh|ঞ n|ট ṭ|ঠ ṭh|ড ḍ|ঢ ḍh|ণ n|ত t|থ th|দ d|ধ dh|ন n|প p|ফ ph|ব b|ভ bh|ম m|য j|র r|ল l|শ sh|ষ sh|স s, sh|হ h|ড় ṛ|ঢ় ṛh|য় y|ৎ t|ং ng",
  "Joined letters": "ক্ষ kkh|জ্ঞ gg|ন্ধ ndh|ন্ত nt|ন্ন nn|ত্র tr|প্র pr|দ্ধ ddh|ক্ত kt|ঙ্গ ngg|স্ক sk|ষ্ট shṭ|চ্ছ chchh|ম্ব mb",
  "Numerals": "০ 0|১ 1|২ 2|৩ 3|৪ 4|৫ 5|৬ 6|৭ 7|৮ 8|৯ 9"
};
