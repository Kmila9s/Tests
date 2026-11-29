-- Recursión de funciones: factorial y Fibonacci (cada llamada con sus propios
-- formales y locales).
library ieee;
use ieee.std_logic_1164.all;

entity recfun is
  port (f5 : out integer; fib10 : out integer; sumd : out integer);
end entity;

architecture sim of recfun is
  function fact(n : natural) return natural is
  begin
    if n <= 1 then
      return 1;
    else
      return n * fact(n - 1);
    end if;
  end function;

  function fib(n : natural) return natural is
    variable a, b : natural;
  begin
    if n < 2 then
      return n;
    end if;
    a := fib(n - 1);
    b := fib(n - 2);
    return a + b;
  end function;

  function sum_down(n : natural) return natural is
    variable acc : natural := 0;
  begin
    for i in 1 to n loop
      acc := acc + i;
    end loop;
    if n = 0 then
      return 0;
    end if;
    return acc + sum_down(n - 1);
  end function;
begin
  process
  begin
    wait for 1 ns;
    f5 <= fact(5);
    fib10 <= fib(10);
    sumd <= sum_down(4);
    wait;
  end process;
end architecture;
