using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Janus.Budget.Data.Migrations.Migrations;

/// <inheritdoc />
public partial class _20261227232333_MoreMccCodes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.InsertData(
            schema: "budget",
            table: "mccs",
            columns: new[] { "code", "english_name", "name" },
            values: new object[,]
            {
                { "0763", "Agricultural cooperatives", "Сельскохозяйственные кооперативы" },
                { "0780", "Landscaping and gardening", "Ландшафтный дизайн и садоводство" },
                { "1520", "General contractors", "Строительство и ремонт" },
                { "1711", "Heating, ventilation and plumbing", "Отопление, вентиляция, сантехника" },
                { "1731", "Electrical work", "Электромонтаж" },
                { "1740", "Masonry, tiling and plastering", "Кладка, плитка, штукатурка" },
                { "1750", "Carpentry", "Плотницкие работы" },
                { "1761", "Roofing", "Кровельные работы" },
                { "1771", "Concrete work", "Бетонные работы" },
                { "1799", "Other construction work", "Прочие строительные работы" },
                { "2741", "Publishing and printing", "Издательства и типографии" },
                { "2842", "Cleaning products", "Чистящие средства" },
                { "3990", "Yandex ecosystem", "Экосистема Яндекса" },
                { "3991", "Sber ecosystem", "Экосистема Сбера" },
                { "4011", "Freight railways", "Железнодорожные грузоперевозки" },
                { "4119", "Ambulance services", "Скорая помощь" },
                { "4225", "Storage and warehousing", "Склады и хранение" },
                { "4457", "Boat rental", "Прокат лодок" },
                { "4468", "Marinas and marine supplies", "Причалы и товары для судов" },
                { "5013", "Wholesale auto parts", "Автозапчасти оптом" },
                { "5021", "Office furniture", "Офисная мебель" },
                { "5039", "Wholesale building materials", "Стройматериалы оптом" },
                { "5044", "Photo and copying equipment", "Фото- и копировальная техника" },
                { "5046", "Commercial equipment", "Торговое оборудование" },
                { "5047", "Medical equipment", "Медицинское оборудование" },
                { "5051", "Metal products", "Металлопрокат" },
                { "5065", "Electrical supplies", "Электротовары" },
                { "5072", "Wholesale hardware", "Скобяные товары оптом" },
                { "5074", "Plumbing and heating supplies", "Сантехника и отопление" },
                { "5085", "Industrial supplies", "Промышленные товары" },
                { "5094", "Wholesale jewellery", "Драгоценности оптом" },
                { "5099", "Other durable goods", "Прочие товары длительного пользования" },
                { "5111", "Paper and office supplies", "Бумага и офисные товары" },
                { "5122", "Wholesale medicines", "Лекарства оптом" },
                { "5131", "Wholesale fabric and haberdashery", "Ткани и галантерея оптом" },
                { "5137", "Uniforms", "Форменная одежда" },
                { "5139", "Wholesale footwear", "Обувь оптом" },
                { "5169", "Chemical products", "Химические товары" },
                { "5172", "Petroleum products", "Нефтепродукты" },
                { "5192", "Wholesale books and press", "Книги и пресса оптом" },
                { "5193", "Wholesale flowers and plants", "Цветы и растения оптом" },
                { "5198", "Wholesale paint", "Краски оптом" },
                { "5199", "Other nondurable goods", "Прочие товары кратковременного пользования" },
                { "5262", "Online marketplaces", "Маркетплейсы" },
                { "5521", "Used car dealers", "Подержанные автомобили" },
                { "5531", "Auto and home supplies", "Товары для авто и дома" },
                { "5551", "Boat dealers", "Продажа лодок и катеров" },
                { "5552", "Electric vehicle charging", "Зарядка электромобилей" },
                { "5561", "Trailers and campers", "Автоприцепы и кемперы" },
                { "5571", "Motorcycle shops", "Мотоциклы" },
                { "5592", "Motor homes", "Дома на колёсах" },
                { "5599", "Other vehicles and machinery", "Прочая техника и транспорт" },
                { "5681", "Fur shops", "Меха и шубы" },
                { "5697", "Tailors and alterations", "Ателье и ремонт одежды" },
                { "5713", "Floor coverings", "Напольные покрытия" },
                { "5718", "Fireplaces and accessories", "Камины и аксессуары" },
                { "5933", "Pawn shops", "Ломбарды" },
                { "5935", "Salvage yards", "Авторазборки и металлолом" },
                { "5950", "Glassware and crystal", "Посуда и хрусталь" },
                { "5960", "Direct marketing of insurance", "Страхование по почте и телефону" },
                { "5963", "Door-to-door sales", "Торговля вразнос" },
                { "5965", "Catalogue and retail sales", "Каталоги и розница" },
                { "5966", "Outbound telemarketing", "Продажи по исходящим звонкам" },
                { "5967", "Inbound telemarketing", "Продажи по входящим звонкам" },
                { "5969", "Other direct marketing", "Прочая дистанционная торговля" },
                { "5972", "Stamps and coins", "Марки и монеты" },
                { "5973", "Religious goods", "Религиозные товары" },
                { "5975", "Hearing aids", "Слуховые аппараты" },
                { "5976", "Orthopaedic goods", "Ортопедические товары" },
                { "5996", "Swimming pools and supplies", "Бассейны и товары для них" },
                { "6050", "Quasi-cash at banks", "Квази-наличные в банках" },
                { "6536", "Domestic transfer to a card", "Перевод на карту внутри страны" },
                { "6537", "Cross-border transfer to a card", "Перевод на карту из другой страны" },
                { "6538", "Transfer from a card", "Перевод с карты" },
                { "6540", "Account and wallet top-ups", "Пополнение счетов и кошельков" },
                { "7012", "Timeshares", "Таймшер" },
                { "7033", "Campgrounds", "Кемпинги" },
                { "7211", "Laundries", "Прачечные" },
                { "7217", "Carpet and upholstery cleaning", "Чистка ковров и мебели" },
                { "7251", "Shoe repair", "Ремонт обуви" },
                { "7261", "Funeral services", "Ритуальные услуги" },
                { "7273", "Dating services", "Знакомства" },
                { "7276", "Tax preparation", "Подготовка налоговых деклараций" },
                { "7277", "Personal counselling", "Консультации по личным вопросам" },
                { "7278", "Shopping services", "Помощь в покупках" },
                { "7296", "Clothing rental", "Прокат одежды" },
                { "7297", "Massage", "Массаж" },
                { "7321", "Credit reporting", "Кредитные отчёты" },
                { "7333", "Commercial photography and graphics", "Фотосъёмка и графика" },
                { "7338", "Copying services", "Копировальные услуги" },
                { "7342", "Pest control and disinfection", "Дезинфекция и дезинсекция" },
                { "7349", "Cleaning services", "Клининг" },
                { "7361", "Recruitment", "Подбор персонала" },
                { "7375", "Information services", "Информационные услуги" },
                { "7379", "Computer repair", "Ремонт компьютеров" },
                { "7392", "Consulting", "Консалтинг" },
                { "7393", "Security and detectives", "Охрана и детективы" },
                { "7394", "Equipment rental", "Прокат оборудования" },
                { "7395", "Photo printing", "Печать фотографий" },
                { "7513", "Truck and trailer rental", "Аренда грузовиков и прицепов" },
                { "7519", "Motor home rental", "Аренда домов на колёсах" },
                { "7534", "Tyre repair", "Шиномонтаж" },
                { "7535", "Car painting", "Покраска автомобилей" },
                { "7549", "Towing", "Эвакуаторы" },
                { "7623", "Fridge and air conditioner repair", "Ремонт холодильников и кондиционеров" },
                { "7629", "Appliance repair", "Ремонт бытовой техники" },
                { "7631", "Watch and jewellery repair", "Ремонт часов и украшений" },
                { "7641", "Furniture repair", "Ремонт мебели" },
                { "7692", "Welding", "Сварочные работы" },
                { "7829", "Film and video production", "Производство кино и видео" },
                { "7911", "Dance studios", "Танцевальные студии" },
                { "7992", "Golf courses", "Гольф" },
                { "7993", "Amusement machines and supplies", "Игровые автоматы и принадлежности" },
                { "8031", "Osteopaths", "Остеопаты" },
                { "8041", "Chiropractors", "Мануальные терапевты" },
                { "8049", "Podiatrists", "Подологи" },
                { "8050", "Nursing and personal care", "Уход и сиделки" },
                { "8241", "Correspondence schools", "Заочное обучение" },
                { "8651", "Political organisations", "Политические организации" },
                { "8675", "Automobile clubs", "Автомобильные клубы" },
                { "8734", "Testing laboratories", "Испытательные лаборатории" },
                { "8911", "Architects and engineers", "Архитекторы и инженеры" },
                { "8931", "Accounting services", "Бухгалтерские услуги" },
                { "9223", "Bail and bonds", "Залоги и поручительства" },
                { "9390", "Gosuslugi public services", "Госуслуги" },
                { "9406", "Government lotteries", "Государственные лотереи" },
                { "9999", "Unknown category", "Категория не определена" }
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "0763");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "0780");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "1520");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "1711");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "1731");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "1740");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "1750");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "1761");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "1771");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "1799");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "2741");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "2842");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "3990");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "3991");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "4011");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "4119");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "4225");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "4457");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "4468");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5013");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5021");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5039");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5044");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5046");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5047");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5051");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5065");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5072");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5074");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5085");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5094");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5099");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5111");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5122");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5131");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5137");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5139");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5169");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5172");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5192");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5193");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5198");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5199");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5262");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5521");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5531");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5551");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5552");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5561");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5571");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5592");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5599");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5681");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5697");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5713");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5718");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5933");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5935");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5950");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5960");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5963");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5965");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5966");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5967");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5969");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5972");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5973");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5975");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5976");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "5996");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "6050");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "6536");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "6537");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "6538");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "6540");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7012");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7033");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7211");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7217");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7251");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7261");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7273");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7276");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7277");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7278");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7296");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7297");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7321");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7333");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7338");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7342");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7349");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7361");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7375");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7379");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7392");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7393");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7394");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7395");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7513");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7519");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7534");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7535");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7549");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7623");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7629");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7631");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7641");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7692");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7829");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7911");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7992");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "7993");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "8031");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "8041");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "8049");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "8050");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "8241");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "8651");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "8675");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "8734");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "8911");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "8931");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "9223");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "9390");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "9406");

        migrationBuilder.DeleteData(
            schema: "budget",
            table: "mccs",
            keyColumn: "code",
            keyValue: "9999");
    }
}
