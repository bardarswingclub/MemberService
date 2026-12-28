namespace MemberService.Tests;

using NUnit.Framework;
using MemberService.Data;
using MemberService.Services;
using Shouldly;


[TestFixture]
public class FeeCalculationTests
{
    [TestCase(900, 300, Description = "Bare forskjellen fra treningsavgiften")]
    [TestCase(500, 0, Description = "Aldri negativt beløp")]
    public void TestClassesFee_AmbassadorWhoHasPayedTraining(int ambassadorPrice, int expected)
    {
        var user = new User
        {
            Payments =
            {
                new Payment { IncludesMembership = true, IncludesTraining = true, PayedAtUtc = TimeProvider.UtcNow }
            }
        };

        var (status, fee) = user.GetClassesFee(new FeeSettings { SocialAmbassadorPrice = ambassadorPrice }, socialAmbassador: true);

        status.ShouldBe(FeeStatus.Unpaid);
        fee.Amount.ShouldBe(expected);
        fee.IncludesClasses.ShouldBeTrue();
    }

    [Test]
    public void TestClassesFee_AmbassadorPaysNormalPriceWhenPriceIsNotSet()
        => new User().GetClassesFee(new FeeSettings(), socialAmbassador: true).Fee.Amount.ShouldBe(1500);

    [TestCase(false, 100, false)]
    [TestCase(true, 0, false)]
    [TestCase(true, 100, true)]
    public void TestSocialAmbassadorAvailable(bool enabled, int price, bool expected)
        => new FeeSettings { SocialAmbassadorEnabled = enabled, SocialAmbassadorPrice = price }.SocialAmbassadorAvailable.ShouldBe(expected);

    [Test]
    public void TestMembershipFee_NoPayments()
    {
        var user = new User();

        var (status, fee) = user.GetMembershipFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Medlemskap");
        fee.Amount.ShouldBe(300);
        fee.AmountInCents.ShouldBe(300_00);
        fee.IncludesMembership.ShouldBeTrue();
        fee.IncludesTraining.ShouldBeFalse();
        fee.IncludesClasses.ShouldBeFalse();
    }

    [Test]
    public void TestMembershipFee_AlreadyPayed()
    {
        var user = new User
        {
            Payments =
                {
                    MembershipPayment()
                }
        };

        var (status, fee) = user.GetMembershipFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Paid);

        fee.ShouldBeNull();
    }

    [Test]
    public void TestMembershipFee_PayedLastYear()
    {
        var user = new User
        {
            Payments =
                {
                    MembershipPayment(-1)
                }
        };

        var (status, fee) = user.GetMembershipFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Medlemskap");
        fee.Amount.ShouldBe(300);
        fee.AmountInCents.ShouldBe(300_00);
        fee.IncludesMembership.ShouldBeTrue();
        fee.IncludesTraining.ShouldBeFalse();
        fee.IncludesClasses.ShouldBeFalse();
    }

    [Test]
    public void TestTrainingFee_NoPayments()
    {
        var user = new User();

        var (status, fee) = user.GetTrainingFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Medlemskap og treningsavgift");
        fee.Amount.ShouldBe(900);
        fee.AmountInCents.ShouldBe(900_00);
        fee.IncludesMembership.ShouldBeTrue();
        fee.IncludesTraining.ShouldBeTrue();
        fee.IncludesClasses.ShouldBeFalse();
    }

    [Test]
    public void TestTrainingFee_AlreadyPayed()
    {
        var user = new User
        {
            Payments =
                {
                    MembershipPayment(),
                    TrainingPayment()
                }
        };

        var (status, fee) = user.GetTrainingFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Paid);

        fee.ShouldBeNull();
    }

    [Test]
    public void TestTrainingFee_PayedLastYear()
    {
        var user = new User
        {
            Payments =
                {
                    MembershipPayment(-1),
                    TrainingPayment(-1)
                }
        };

        var (status, fee) = user.GetTrainingFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Medlemskap og treningsavgift");
        fee.Amount.ShouldBe(900);
        fee.AmountInCents.ShouldBe(900_00);
        fee.IncludesMembership.ShouldBeTrue();
        fee.IncludesTraining.ShouldBeTrue();
        fee.IncludesClasses.ShouldBeFalse();
    }

    [Test]
    public void TestTrainingFee_MembershipPayed()
    {
        var user = new User
        {
            Payments =
                {
                    MembershipPayment()
                }
        };

        var (status, fee) = user.GetTrainingFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Treningsavgift");
        fee.Amount.ShouldBe(600);
        fee.AmountInCents.ShouldBe(600_00);
        fee.IncludesMembership.ShouldBeFalse();
        fee.IncludesTraining.ShouldBeTrue();
        fee.IncludesClasses.ShouldBeFalse();
    }

    [Test]
    public void TestClassesFee_NoPayments()
    {
        var user = new User();

        var (status, fee) = user.GetClassesFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Medlemskap og kursavgift");
        fee.Amount.ShouldBe(1500);
        fee.AmountInCents.ShouldBe(1500_00);
        fee.IncludesMembership.ShouldBeTrue();
        fee.IncludesTraining.ShouldBeTrue();
        fee.IncludesClasses.ShouldBeTrue();
    }

    [Test]
    public void TestClassesFee_AlreadyPayed()
    {
        var user = new User
        {
            Payments =
                {
                    MembershipPayment(),
                    TrainingPayment(),
                    ClassesPayment()
                }
        };

        var (status, fee) = user.GetClassesFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Paid);

        fee.ShouldBeNull();
    }

    [Test]
    public void TestClassesFee_PayedLastYear()
    {
        var user = new User
        {
            Payments =
                {
                    MembershipPayment(-1),
                    TrainingPayment(-1),
                    ClassesPayment(-1)
                }
        };

        var (status, fee) = user.GetClassesFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Medlemskap og kursavgift");
        fee.Amount.ShouldBe(1500);
        fee.AmountInCents.ShouldBe(1500_00);
        fee.IncludesMembership.ShouldBeTrue();
        fee.IncludesTraining.ShouldBeTrue();
        fee.IncludesClasses.ShouldBeTrue();
    }

    [Test]
    public void TestClassesFee_MembershipPayed()
    {
        var user = new User
        {
            Payments =
                {
                    MembershipPayment()
                }
        };

        var (status, fee) = user.GetClassesFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Kursavgift");
        fee.Amount.ShouldBe(1200);
        fee.AmountInCents.ShouldBe(1200_00);
        fee.IncludesMembership.ShouldBeFalse();
        fee.IncludesTraining.ShouldBeTrue();
        fee.IncludesClasses.ShouldBeTrue();
    }

    [Test]
    public void TestClassesFee_TrainingPayed()
    {
        var user = new User
        {
            Payments =
                {
                    MembershipPayment(),
                    TrainingPayment()
                }
        };

        var (status, fee) = user.GetClassesFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Kursavgift");
        fee.Amount.ShouldBe(600);
        fee.AmountInCents.ShouldBe(600_00);
        fee.IncludesMembership.ShouldBeFalse();
        fee.IncludesTraining.ShouldBeFalse();
        fee.IncludesClasses.ShouldBeTrue();
    }

    [Test]
    public void TestMembershipFee_ExemptTraining_NoPayments()
    {
        var user = new User
        {
            ExemptFromTrainingFee = true
        };

        var (status, fee) = user.GetMembershipFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Medlemskap");
        fee.Amount.ShouldBe(300);
        fee.AmountInCents.ShouldBe(300_00);
        fee.IncludesMembership.ShouldBeTrue();
        fee.IncludesTraining.ShouldBeFalse();
        fee.IncludesClasses.ShouldBeFalse();
    }

    [Test]
    public void TestTrainingFee_ExemptTraining_NoPayments()
    {
        var user = new User
        {
            ExemptFromTrainingFee = true
        };

        var (status, fee) = user.GetTrainingFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpayable);

        fee.ShouldBeNull();
    }

    [Test]
    public void TestClassesFee_ExemptTraining_NoPayments()
    {
        var user = new User
        {
            ExemptFromTrainingFee = true
        };

        var (status, fee) = user.GetClassesFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Medlemskap og kursavgift");
        fee.Amount.ShouldBe(900);
        fee.AmountInCents.ShouldBe(900_00);
        fee.IncludesMembership.ShouldBeTrue();
        fee.IncludesTraining.ShouldBeFalse();
        fee.IncludesClasses.ShouldBeTrue();
    }

    [Test]
    public void TestClassesFee_ExemptTraining_MembershipPayed()
    {
        var user = new User
        {
            ExemptFromTrainingFee = true,
            Payments =
                {
                    MembershipPayment()
                }
        };

        var (status, fee) = user.GetClassesFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Kursavgift");
        fee.Amount.ShouldBe(600);
        fee.AmountInCents.ShouldBe(600_00);
        fee.IncludesMembership.ShouldBeFalse();
        fee.IncludesTraining.ShouldBeFalse();
        fee.IncludesClasses.ShouldBeTrue();
    }

    [Test]
    public void TestMembershipFee_ExemptTrainingAndClasses_NoPayments()
    {
        var user = new User
        {
            ExemptFromTrainingFee = true,
            ExemptFromClassesFee = true
        };

        var (status, fee) = user.GetMembershipFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Medlemskap");
        fee.Amount.ShouldBe(300);
        fee.AmountInCents.ShouldBe(300_00);
        fee.IncludesMembership.ShouldBeTrue();
        fee.IncludesTraining.ShouldBeFalse();
        fee.IncludesClasses.ShouldBeFalse();
    }

    [Test]
    public void TestTrainingFee_ExemptTrainingAndClasses_NoPayments()
    {
        var user = new User
        {
            ExemptFromTrainingFee = true,
            ExemptFromClassesFee = true
        };

        var (status, fee) = user.GetTrainingFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpayable);

        fee.ShouldBeNull();
    }

    [Test]
    public void TestClassesFee_ExemptTrainingAndClasses_NoPayments()
    {
        var user = new User
        {
            ExemptFromTrainingFee = true,
            ExemptFromClassesFee = true
        };

        var (status, fee) = user.GetClassesFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpayable);

        fee.ShouldBeNull();
    }

    [Test]
    public void TestClassesFee_ExemptTrainingAndClasses_MembershipPayed()
    {
        var user = new User
        {
            ExemptFromTrainingFee = true,
            ExemptFromClassesFee = true,
            Payments =
                {
                    MembershipPayment()
                }
        };

        var (status, fee) = user.GetClassesFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Paid);

        fee.ShouldBeNull();
    }

    [Test]
    public void TestMembershipFee_ExemptClasses_NoPayments()
    {
        var user = new User
        {
            ExemptFromClassesFee = true
        };

        var (status, fee) = user.GetMembershipFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Medlemskap");
        fee.Amount.ShouldBe(300);
        fee.AmountInCents.ShouldBe(300_00);
        fee.IncludesMembership.ShouldBeTrue();
        fee.IncludesTraining.ShouldBeFalse();
        fee.IncludesClasses.ShouldBeFalse();
    }

    [Test]
    public void TestTrainingFee_ExemptClasses_NoPayments()
    {
        var user = new User
        {
            ExemptFromClassesFee = true
        };

        var (status, fee) = user.GetTrainingFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpaid);

        fee.Description.ShouldBe("Medlemskap og treningsavgift");
        fee.Amount.ShouldBe(900);
        fee.AmountInCents.ShouldBe(900_00);
        fee.IncludesMembership.ShouldBeTrue();
        fee.IncludesTraining.ShouldBeTrue();
        fee.IncludesClasses.ShouldBeFalse();
    }

    [Test]
    public void TestClassesFee_ExemptClasses_NoPayments()
    {
        var user = new User
        {
            ExemptFromClassesFee = true
        };

        var (status, fee) = user.GetClassesFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpayable);

        fee.ShouldBeNull();
    }

    [Test]
    public void TestClassesFee_ExemptClasses_MembershipPayed()
    {
        var user = new User
        {
            ExemptFromClassesFee = true,
            Payments =
                {
                    MembershipPayment()
                }
        };

        var (status, fee) = user.GetClassesFee(new FeeSettings());

        status.ShouldBe(FeeStatus.Unpayable);

        fee.ShouldBeNull();
    }

    private static Payment MembershipPayment(int years = 0) => new Payment
    {
        IncludesMembership = true,
        PayedAtUtc = DateTime.UtcNow.AddYears(years)
    };

    private static Payment TrainingPayment(int years = 0) => new Payment
    {
        IncludesTraining = true,
        PayedAtUtc = DateTime.UtcNow.AddYears(years)
    };

    private static Payment ClassesPayment(int years = 0) => new Payment
    {
        IncludesClasses = true,
        PayedAtUtc = DateTime.UtcNow.AddYears(years)
    };
}
