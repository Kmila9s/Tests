-- C3 (v3.2.5): an out/inout signal formal associated with a part of a signal drives that part.
library ieee;
use ieee.std_logic_1164.all;

entity c3 is
end entity;

architecture sim of c3 is
  type pair_t is record
    a : std_logic;
    b : std_logic_vector(1 downto 0);
  end record;
  signal s : std_logic_vector(3 downto 0) := "0000";
  signal r : pair_t := (a => '0', b => "00");
  signal ra : std_logic;
  signal rb : std_logic_vector(1 downto 0);
  procedure pulse(signal q : out std_logic; constant n : in natural) is
  begin
    for i in 1 to n loop
      q <= '1';
      wait for 1 ns;
      q <= '0';
      wait for 1 ns;
    end loop;
  end procedure;
  procedure put(signal q : out std_logic_vector(1 downto 0); constant v : in std_logic_vector(1 downto 0)) is
  begin
    q <= v;
  end procedure;
begin
  ra <= r.a;
  rb <= r.b;
  process
  begin
    pulse(s(1), 2);
    put(s(3 downto 2), "10");
    put(r.b, "11");
    wait for 1 ns;
    pulse(r.a, 1);
    wait;
  end process;
end architecture;
