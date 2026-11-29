-- G108: procedimiento con variables, if y lazo llamado desde un proceso con lista
-- de sensibilidad y como llamada concurrente.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity g108 is
  port (q1 : out unsigned(3 downto 0); q2 : out unsigned(3 downto 0); d_o : out unsigned(3 downto 0));
end entity;

architecture sim of g108 is
  signal d : unsigned(3 downto 0) := "0000";

  procedure acc(signal x : in unsigned(3 downto 0); signal y : out unsigned(3 downto 0)) is
    variable t : unsigned(3 downto 0);
  begin
    t := x;
    if t > 5 then
      t := t - 5;
    end if;
    for i in 0 to 1 loop
      t := t + 1;
    end loop;
    y <= t;
  end procedure;
begin
  d_o <= d;
  process
  begin
    for i in 0 to 9 loop
      d <= to_unsigned(i, 4);
      wait for 1 ns;
    end loop;
    wait;
  end process;

  process (d)
  begin
    acc(d, q1);
  end process;

  acc(d, q2);
end architecture;
