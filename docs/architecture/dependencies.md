## Структура и зависимости
В директорията src са четирите проекта на Pmg. Стрелката показва кой проект използва друг проект.

- Domain съдържа бизнес правилата и няма зависимости от останалите проекти.
- Application → Domain. Тук се определят операциите, проверките, обектите за пренос на данни и интерфейсите към външни услуги.
- Infrastructure → Application и Domain. Тук се реализират достъпът до данни и миграциите.
- Api → Application и Infrastructure. Api използва Infrastructure само за регистрация на зависимости.

В tests са Pmg.UnitTests и Pmg.IntegrationTests. Директорията docs съдържа документацията, а scripts съдържа генератора на този документ.
Бизнес операциите са в Application/Services. Infrastructure реализира договорите от Application/Contracts чрез EF Core, Identity, SkiaSharp и AWSSDK.S3.
