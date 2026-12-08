using Microsoft.EntityFrameworkCore;
using MotoGarage.Domain;

namespace MotoGarage.Data;

internal static class SeedCatalog
{
    public static void Apply(ModelBuilder builder)
    {
        builder.Entity<Category>().HasData(
            new Category { Id = 1, Name = "Преди каране", Description = "Проверки, които можеш да включиш в подготовката си." },
            new Category { Id = 2, Name = "Периодична поддръжка", Description = "Организирай обслужването по графика на производителя." },
            new Category { Id = 3, Name = "След каране и съхранение", Description = "Подготви мотора за следващото каране или за престой." });

        builder.Entity<Workshop>().HasData(
            new Workshop { Id = 1, Name = "Trail Garage", Description = "Демонстрационен сервиз за ендуро и мотокрос." },
            new Workshop { Id = 2, Name = "Road Workshop", Description = "Демонстрационен сервиз за пътни мотоциклети." });

        (string Title, string Description, int Minutes, decimal Cost, int Category, int Workshop, GuideLevel Level)[] guides =
        [
            ("Гуми и налягане", "Запиши стойностите за студени гуми от ръководството на мотоциклета. Преди каране сравни измереното налягане с тях и огледай гумите за видими повреди.", 10, 0, 1, 2, GuideLevel.Beginner),
            ("Оглед на веригата", "Провери за видими повреди, сухи звена и неравномерно движение. За стойността на хлабината и начина на измерване използвай ръководството за твоя модел.", 15, 0, 1, 1, GuideLevel.Beginner),
            ("Светлини и сигнализация", "Провери дали фаровете, стопът, мигачите и клаксонът работят преди пътуване. Запиши какво изисква внимание.", 10, 0, 1, 2, GuideLevel.Beginner),
            ("Смяна на масло и филтър", "Потвърди интервала, спецификацията и количеството масло от ръководството. Запиши датата и пробега след обслужване.", 45, 50, 2, 1, GuideLevel.Intermediate),
            ("Обслужване на въздушния филтър", "Провери вида на филтъра и графика за поддръжка. При каране по прах сверявай интервалите за тежки условия с ръководството.", 30, 20, 2, 1, GuideLevel.Intermediate),
            ("Преглед на спирачната система", "Планирай сервизен преглед при промяна в усещането на лоста, видими течове или съмнение за износване. Запази резултата от прегледа.", 45, 35, 2, 2, GuideLevel.Advanced),
            ("Измиване след офроуд", "Отстрани натрупаната кал според указанията за измиване на производителя. След това огледай за разхлабени или повредени части.", 25, 5, 3, 1, GuideLevel.Beginner),
            ("Подготовка за зимен престой", "Прегледай указанията за съхранение и планирай отделно задачите за горивото, акумулатора и мястото за паркиране.", 60, 25, 3, 2, GuideLevel.Intermediate),
            ("Проверка след дълъг престой", "Преди първото каране провери записаните задачи по съхранението и планирай преглед, ако има неизяснени проблеми.", 30, 0, 3, 2, GuideLevel.Beginner)
        ];

        builder.Entity<Guide>().HasData(guides.Select((item, index) => new Guide
        {
            Id = index + 1, Title = item.Title, Description = item.Description,
            Minutes = item.Minutes, Cost = item.Cost, CategoryId = item.Category,
            WorkshopId = item.Workshop, Level = item.Level
        }).ToArray());
    }
}
