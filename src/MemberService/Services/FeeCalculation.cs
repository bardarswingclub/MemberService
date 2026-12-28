namespace MemberService.Services;

using MemberService.Data;

public enum FeeStatus
{
    Unpaid,
    Paid,
    Unpayable,
}

/// <summary>Hvorfor en avgift ikke kan betales ennå.</summary>
public enum FeeBlock
{
    None,
    SignupNotStarted,
    NoCourseSpot,
}

public static class FeeCalculation
{
    /// <summary>Så mange kurs dekker kursavgiften. Fra og med det neste betaler man for ekstra kurs.</summary>
    public const int CoursesIncludedInClassesFee = 2;

    public static (FeeStatus FeeStatus, Fee Fee) GetFee(this User user, string key, FeeSettings prices, bool socialAmbassador = false)
        => key switch
        {
            Fee.Membership => user.GetMembershipFee(prices),
            Fee.Training => user.GetTrainingFee(prices),
            Fee.Classes => user.GetClassesFee(prices, socialAmbassador),
            _ => throw new ArgumentException($"Ukjent avgift {key}", nameof(key)),
        };

    public static (FeeStatus FeeStatus, Fee Fee) GetMembershipFee(this User user, FeeSettings prices)
    {
        if (user is not null)
        {
            if (user.HasPayedMembershipThisYear())
                return (FeeStatus.Paid, null);
        }

        return (
            FeeStatus.Unpaid,
            new Fee("Medlemskap", prices.MembershipPrice, includesMembership: true)
        );
    }

    public static (FeeStatus FeeStatus, Fee Fee) GetTrainingFee(this User user, FeeSettings prices)
    {
        if (user is not null)
        {
            if (user.HasPayedTrainingFeeThisSemester())
                return (FeeStatus.Paid, null);

            if (user.ExemptFromTrainingFee)
                return (FeeStatus.Unpayable, null);

            if (user.HasPayedMembershipThisYear())
                return (
                    FeeStatus.Unpaid,
                    new Fee("Treningsavgift", prices.TrainingPrice, includesTraining: true)
                );
        }

        return (
            FeeStatus.Unpaid,
            new Fee("Medlemskap og treningsavgift", prices.MembershipPrice + prices.TrainingPrice, includesMembership: true, includesTraining: true)
        );
    }

    /// <param name="socialAmbassador">Sosialambassadører betaler sin egen pris, så lenge den er satt.</param>
    public static (FeeStatus FeeStatus, Fee Fee) GetClassesFee(this User user, FeeSettings prices, bool socialAmbassador = false)
    {
        socialAmbassador = socialAmbassador && prices.SocialAmbassadorPrice > 0;

        var classesPrice = socialAmbassador ? prices.SocialAmbassadorPrice : prices.ClassesPrice;
        // Prisen for sosialambassadører kan være lavere enn treningsavgiften, men ingen skal få penger tilbake
        var withoutTraining = Math.Max(classesPrice - prices.TrainingPrice, 0);
        var suffix = socialAmbassador ? " (sosialambassadør)" : "";

        if (user is not null)
        {
            if (user.HasPayedClassesFeeThisSemester())
                return (FeeStatus.Paid, null);

            if (user.ExemptFromClassesFee)
                return (FeeStatus.Unpayable, null);

            if (user.HasPayedTrainingFeeThisSemester())
                return (
                    FeeStatus.Unpaid,
                    new Fee("Kursavgift" + suffix, withoutTraining, includesClasses: true)
                );

            if (user.HasPayedMembershipThisYear())
                return (
                    FeeStatus.Unpaid,
                    new Fee("Kursavgift" + suffix, classesPrice, includesTraining: true, includesClasses: true)
                );

            if (user.ExemptFromTrainingFee)
                return (
                    FeeStatus.Unpaid,
                    new Fee("Medlemskap og kursavgift" + suffix, withoutTraining + prices.MembershipPrice, includesMembership: true, includesClasses: true)
                );
        }

        return (
            FeeStatus.Unpaid,
            new Fee("Medlemskap og kursavgift" + suffix, prices.MembershipPrice + classesPrice, includesMembership: true, includesTraining: true, includesClasses: true)
        );
    }

    /// <summary>
    /// Medlemskap kan ikke betales før kurspåmeldingen har åpnet, og kursavgift ikke før man har fått plass på et kurs.
    /// </summary>
    public static FeeBlock GetBlock(this Fee fee, DateTime? signupOpensAt, bool hasCourseSpot)
    {
        if (fee is null) return FeeBlock.None;

        if (fee.IncludesMembership && !(signupOpensAt <= TimeProvider.UtcNow)) return FeeBlock.SignupNotStarted;

        if (fee.IncludesClasses && !hasCourseSpot) return FeeBlock.NoCourseSpot;

        return FeeBlock.None;
    }

    /// <param name="acceptedCourses">Antall kurs medlemmet allerede deltar på dette semesteret.</param>
    public static decimal GetExtraCoursePrice(this User user, FeeSettings prices, int acceptedCourses)
        => user.ExemptFromClassesFee || acceptedCourses < CoursesIncludedInClassesFee
            ? 0
            : prices.ExtraCoursePrice;
}
