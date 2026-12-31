// The ready check of handoff F12. No imports: scripts/check-citations.mjs loads this file on its own.
// questions.test.ts runs the code below, so change an answer only together with its code.

export type Language = "csharp" | "python" | "javascript";

export const languages: { key: Language; name: string }[] = [
  { key: "csharp", name: "C#" },
  { key: "python", name: "Python" },
  { key: "javascript", name: "JavaScript" },
];

export interface Question {
  prompt: string;
  code: Record<Language, string>;
  /** Fixed order. "I am not sure" is added by the page. */
  options: string[];
  answer: string;
  why: string;
}

export const questions: Question[] = [
  {
    prompt: "What is printed?",
    code: {
      csharp: `int a = 5;
int b = a;
a = 8;
Console.WriteLine(b);`,
      python: `a = 5
b = a
a = 8
print(b)`,
      javascript: `let a = 5;
let b = a;
a = 8;
console.log(b);`,
    },
    options: ["8", "5", "13", "An error"],
    answer: "5",
    why: "`b` got the value 5 before `a` changed.",
  },
  {
    prompt: "What is printed?",
    code: {
      csharp: `int total = 0;
foreach (int n in new[] { 4, 7, 10, 3 })
{
    if (n > 5)
    {
        total = total + n;
    }
}
Console.WriteLine(total);`,
      python: `total = 0
for n in [4, 7, 10, 3]:
    if n > 5:
        total = total + n
print(total)`,
      javascript: `let total = 0;
for (const n of [4, 7, 10, 3]) {
  if (n > 5) {
    total = total + n;
  }
}
console.log(total);`,
    },
    options: ["24", "10", "17", "7"],
    answer: "17",
    why: "Only 7 and 10 are greater than 5.",
  },
  {
    prompt: "What is printed?",
    code: {
      csharp: `int Fee(int days)
{
    if (days <= 0)
    {
        return 0;
    }
    return days * 10;
}
Console.WriteLine(Fee(3) + Fee(0));`,
      python: `def fee(days):
    if days <= 0:
        return 0
    return days * 10

print(fee(3) + fee(0))`,
      javascript: `function fee(days) {
  if (days <= 0) {
    return 0;
  }
  return days * 10;
}
console.log(fee(3) + fee(0));`,
    },
    options: ["30", "0", "40", "33"],
    answer: "30",
    why: "The first call gives 30 and the second gives 0.",
  },
  {
    prompt: 'Who is in the list "names" at the end?',
    code: {
      csharp: `var people = new[]
{
    new { Name = "Ana", Age = 17 },
    new { Name = "Ben", Age = 21 },
    new { Name = "Cy", Age = 30 },
};
var names = new List<string>();
foreach (var p in people)
{
    if (p.Age >= 18)
    {
        names.Add(p.Name);
    }
}`,
      python: `people = [
    {"name": "Ana", "age": 17},
    {"name": "Ben", "age": 21},
    {"name": "Cy", "age": 30},
]
names = []
for p in people:
    if p["age"] >= 18:
        names.append(p["name"])`,
      javascript: `const people = [
  { name: "Ana", age: 17 },
  { name: "Ben", age: 21 },
  { name: "Cy", age: 30 },
];
const names = [];
for (const p of people) {
  if (p.age >= 18) {
    names.push(p.name);
  }
}`,
    },
    options: ["Ana, Ben and Cy", "Only Cy", "Nobody", "Ben and Cy"],
    answer: "Ben and Cy",
    why: "Ben and Cy are 18 or older.",
  },
  {
    prompt: "This must return the largest number. For which input is it wrong?",
    code: {
      csharp: `int Largest(int[] numbers)
{
    int result = 0;
    foreach (int n in numbers)
    {
        if (n > result)
        {
            result = n;
        }
    }
    return result;
}`,
      python: `def largest(numbers):
    result = 0
    for n in numbers:
        if n > result:
            result = n
    return result`,
      javascript: `function largest(numbers) {
  let result = 0;
  for (const n of numbers) {
    if (n > result) {
      result = n;
    }
  }
  return result;
}`,
    },
    options: ["3, 9, 2", "-5, -2", "7", "4, 4"],
    answer: "-5, -2",
    why: "It starts at 0, and all the numbers are below 0.",
  },
];

export interface Course {
  name: string;
  url: string;
}

/** Handoff F12.5. A person opens the four pages two times a year: a dead link is all a script sees. */
export const courses: Record<Language | "cs50x", Course> = {
  csharp: {
    name: "Foundational C# with Microsoft, freeCodeCamp",
    url: "https://www.freecodecamp.org/learn/foundational-c-sharp-with-microsoft/",
  },
  python: {
    name: "Python Programming Fundamentals, freeCodeCamp",
    url: "https://www.freecodecamp.org/learn/python-programming-fundamentals/",
  },
  javascript: {
    name: "Web Design with HTML, CSS, and JavaScript, freeCodeCamp",
    url: "https://www.freecodecamp.org/learn/html-css-javascript/",
  },
  cs50x: {
    name: "CS50x, Introduction to Computer Science, Harvard",
    url: "https://cs50.harvard.edu/x/",
  },
};
