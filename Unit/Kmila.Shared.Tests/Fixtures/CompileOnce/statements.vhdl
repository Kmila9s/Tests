-- v3.2.2 compile-once guard: statements that used to keep VHDL text and
-- re-parse it while simulating (assert, report/'image, case on an expression,
-- with…select, when…else, exit/next when, while).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity statements is
  port (y : out std_logic_vector(1 downto 0); z : out std_logic; w : out integer; m : out std_logic);
end entity;

architecture sim of statements is
  constant LIMIT : integer := 6;
  signal n : unsigned(3 downto 0) := (others => '0');
  signal sel : std_logic_vector(1 downto 0) := "00";
begin
  sel <= std_logic_vector(n(1 downto 0));

  with sel select
    y <= "11" when "00",
         "10" when "01",
         "01" when others;

  z <= '1' when n > 3 else '0';

  assert n /= 15 report "n reached " & integer'image(to_integer(n)) severity note;

  count : process
  begin
    wait for 1 ns;
    n <= n + 1;
    report "tick " & integer'image(to_integer(n));
  end process;

  work_p : process (n)
    variable k : integer;
    variable acc : integer;
  begin
    case to_integer(n) is
      when 0 => m <= '0';
      when 1 | 2 => m <= '1';
      when others => m <= 'X';
    end case;
    k := 0;
    acc := 0;
    while k < LIMIT loop
      k := k + 1;
      next when k = 2;
      exit when k = 5;
      acc := acc + k;
    end loop;
    w <= acc;
  end process;
end architecture;
