using System;
namespace WorldGen.Core
{
    public static class ForagerLifeHistory
    {
        static readonly double AtFive=Math.Exp(-.085*5),AtFifteen=AtFive*Math.Exp(-.012*10),AtFifty=AtFifteen*Math.Exp(-.011*35);
        public static double Survival(double age)=>age<=0?1:age<5?Math.Exp(-.085*age):age<15?AtFive*Math.Exp(-.012*(age-5)):age<50?AtFifteen*Math.Exp(-.011*(age-15)):AtFifty*Math.Exp(-.035*(Math.Exp((age-50)/8)-1));
        public static double Lifetime(int seed,long id,bool adultFounder=false)
        {
            double draw=Rng.Value(seed,"individual-lifetime",unchecked((int)id^(int)(id>>32)));
            // A person introduced specifically as an adult parent is sampled
            // conditional on reaching adulthood. Children use the full life table.
            if(adultFounder)draw*=Survival(18);
            // Invert the same continuous life table directly. Birth records
            // are queried often; 32 exponential-search steps per relative
            // made unseen political successions unnecessarily expensive.
            double age=draw>=AtFive?-Math.Log(draw)/.085:
                draw>=AtFifteen?5-Math.Log(draw/AtFive)/.012:
                draw>=AtFifty?15-Math.Log(draw/AtFifteen)/.011:
                50+8*Math.Log(1-Math.Log(Math.Max(double.Epsilon,draw)/AtFifty)/.035);
            return D.Q(D.Clamp(age,adultFounder?18:0,100),1000000);
        }
    }
}
